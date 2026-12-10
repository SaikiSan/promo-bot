using Microsoft.EntityFrameworkCore;
using Promo.Publisher.WhatsApp.Application.DTOs;
using Promo.Publisher.WhatsApp.Application.Features.Candidates.Commands;
using Promo.Publisher.WhatsApp.Application.Features.Candidates.Queries;
using Promo.Publisher.WhatsApp.Application.Features.Deliveries.Queries;
using Promo.Publisher.WhatsApp.Application.Features.Publishing.Commands;
using ResultStatus = Ardalis.Result.ResultStatus;

namespace Promo.Publisher.WhatsApp.Tests.Application;

/// <summary>Register → choose → send, through MediatR, EF, Dapper and Postgres, with a fake WhatsApp.</summary>
[TestFixture]
[Category("Integration")]
public class PublisherFlowTests
{
    private PublisherHost _host = null!;
    private long _nextPromotionId;

    [OneTimeSetUp]
    public async Task OneTimeSetUp() => _host = await PublisherHost.StartAsync();

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    [SetUp]
    public async Task SetUp()
    {
        await _host.ResetAsync();
        _host.WhatsApp.Reset();
        _host.Clock.SetUtcNow(PublisherHost.Start);
    }

    private DateTimeOffset Now => _host.Clock.GetUtcNow();

    private async Task<long> RegisterAsync(decimal score, string product = "MLB1", string? image = "https://img/1.jpg",
        TimeSpan? validFor = null, string store = "mercadolivre")
    {
        var id = ++_nextPromotionId;
        var result = await _host.SendAsync(new CandidateRegisterCommand(
            store, id, product, score, $"oferta {id} ({product}, score {score})", image,
            $"https://link/{id}", Now + (validFor ?? TimeSpan.FromHours(2))));
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    private async Task<PublishResultDTO> PublishAsync(bool ignoreSchedule = false)
    {
        var result = await _host.SendAsync(new PublishNextCommand(ignoreSchedule));
        result.IsSuccess.Should().BeTrue();
        return result.Value;
    }

    [Test]
    public async Task Register_SameEventTwice_ShouldKeepOneCandidate()
    {
        var command = new CandidateRegisterCommand("mercadolivre", 777, "MLB1", 30, "msg", null, "https://l", Now.AddHours(2));

        var first = await _host.SendAsync(command);
        var second = await _host.SendAsync(command);

        second.Value.Should().Be(first.Value);
        (await _host.WithDbAsync(db => db.Candidates.CountAsync())).Should().Be(1);
    }

    [Test]
    public async Task Register_Invalid_ShouldBeInvalid()
    {
        var result = await _host.SendAsync(new CandidateRegisterCommand("", 0, "", 1, "", null, "", Now));

        result.Status.Should().Be(ResultStatus.Invalid);
    }

    [Test]
    public async Task Publish_ShouldSendTheHighestScore_WithImageAndCaption_AndRecordTheDelivery()
    {
        await RegisterAsync(20, "MLB1");
        var best = await RegisterAsync(45, "MLB2", image: "https://img/best.jpg");
        await RegisterAsync(30, "MLB3");

        var result = await PublishAsync();

        result.Outcome.Should().Be(PublishOutcome.Sent);
        result.CandidateId.Should().Be(best);
        result.MessageId.Should().Be("MSG1");
        _host.WhatsApp.Sent.Should().ContainSingle().Which.Should().Be(($"oferta {_nextPromotionId - 1} (MLB2, score 45)", "https://img/best.jpg"));

        var delivery = await _host.WithDbAsync(db => db.Deliveries.AsNoTracking().SingleAsync());
        delivery.Should().BeEquivalentTo(new { CandidateId = best, Channel = "whatsapp", MessageId = "MSG1", Error = (string?)null, SentAt = Now });
    }

    [Test]
    public async Task Publish_ShouldNotResendACandidate_AndThenPickTheNextOne()
    {
        var first = await RegisterAsync(50, "MLB1");
        var second = await RegisterAsync(40, "MLB2");

        (await PublishAsync()).CandidateId.Should().Be(first);
        (await PublishAsync()).CandidateId.Should().Be(second);
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.NothingToSend);
    }

    [Test]
    public async Task Publish_ShouldSkipExpiredCandidates()
    {
        await RegisterAsync(90, "MLB1", validFor: TimeSpan.FromMinutes(30));
        var valid = await RegisterAsync(10, "MLB2", validFor: TimeSpan.FromHours(2));
        _host.Clock.Advance(TimeSpan.FromMinutes(31));

        (await PublishAsync()).CandidateId.Should().Be(valid);
    }

    [Test]
    public async Task Publish_ShouldNotSendTheSameProductWithin24h_EvenFromANewPromotion()
    {
        await RegisterAsync(50, "MLB1");
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Sent);

        _host.Clock.Advance(TimeSpan.FromHours(3));
        await RegisterAsync(80, "MLB1", validFor: TimeSpan.FromDays(2)); // newer promotion of the same product
        var other = await RegisterAsync(10, "MLB2", validFor: TimeSpan.FromDays(2));
        var sameIdOtherStore = await RegisterAsync(5, "MLB1", store: "amazon", validFor: TimeSpan.FromDays(2));

        // ignoreSchedule: three sends on the same day would hit the daily limit of the test settings
        (await PublishAsync(ignoreSchedule: true)).CandidateId.Should().Be(other);
        (await PublishAsync(ignoreSchedule: true)).CandidateId.Should().Be(sameIdOtherStore);
        (await PublishAsync(ignoreSchedule: true)).Outcome.Should().Be(PublishOutcome.NothingToSend);

        _host.Clock.Advance(TimeSpan.FromHours(21) + TimeSpan.FromMinutes(1)); // just over 24h after the first send
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Sent);
    }

    [Test]
    public async Task Publish_Failure_ShouldRecordTheError_AndGiveUpAfterMaxAttempts()
    {
        var candidate = await RegisterAsync(50, "MLB1");
        _host.WhatsApp.FailWith = "Evolution API 500: boom";

        var first = await PublishAsync();
        first.Outcome.Should().Be(PublishOutcome.Failed);
        first.CandidateId.Should().Be(candidate);
        first.Error.Should().Be("Evolution API 500: boom");
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Failed);
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.NothingToSend); // MaxAttemptsPerCandidate = 2

        var errors = await _host.WithDbAsync(db => db.Deliveries.AsNoTracking().Select(d => d.Error).ToListAsync());
        errors.Should().Equal("Evolution API 500: boom", "Evolution API 500: boom");
    }

    [Test]
    public async Task Publish_WhenWhatsAppIsDisconnected_ShouldNotSpendAnAttempt()
    {
        await RegisterAsync(50, "MLB1");
        _host.WhatsApp.State = "close";

        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.WhatsAppDisconnected);
        (await _host.WithDbAsync(db => db.Deliveries.CountAsync())).Should().Be(0);

        _host.WhatsApp.State = "open";
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Sent);
    }

    [TestCase(23, 30)]
    [TestCase(2, 0)]
    [TestCase(6, 59)]
    public async Task Publish_DuringQuietHours_ShouldNotSend(int localHour, int localMinute)
    {
        await RegisterAsync(50, "MLB1", validFor: TimeSpan.FromDays(3));
        _host.Clock.SetUtcNow(new DateTimeOffset(2026, 11, 21, localHour, localMinute, 0, TimeSpan.FromHours(-3)).ToUniversalTime());

        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.QuietHours);
        (await PublishAsync(ignoreSchedule: true)).Outcome.Should().Be(PublishOutcome.Sent);
    }

    [Test]
    public async Task Publish_DailyLimit_ShouldCountOnlySuccessfulSendsOfTheLocalDay()
    {
        // 21:00 local = 00:00 UTC of the next day: still the same local day for the limit.
        _host.Clock.SetUtcNow(new DateTimeOffset(2026, 11, 20, 20, 0, 0, TimeSpan.FromHours(-3)).ToUniversalTime());
        for (var i = 1; i <= 5; i++)
            await RegisterAsync(50 - i, $"MLB{i}", validFor: TimeSpan.FromDays(1));

        _host.WhatsApp.FailWith = "boom";
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Failed); // failures do not count
        _host.WhatsApp.FailWith = null;

        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Sent);
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Sent);
        _host.Clock.Advance(TimeSpan.FromHours(1.5)); // 21:30 local, 00:30 UTC
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Sent);
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.DailyLimitReached); // DailyLimit = 3

        _host.Clock.SetUtcNow(new DateTimeOffset(2026, 11, 21, 8, 0, 0, TimeSpan.FromHours(-3)).ToUniversalTime());
        (await PublishAsync()).Outcome.Should().Be(PublishOutcome.Sent);
    }

    [Test]
    public async Task Publish_WithoutImage_ShouldSendOnlyTheText()
    {
        await RegisterAsync(50, "MLB1", image: null);

        await PublishAsync();

        _host.WhatsApp.Sent.Single().ImageUrl.Should().BeNull();
    }

    [Test]
    public async Task Queries_ShouldShowPendingCandidatesAndDeliveries()
    {
        var sent = await RegisterAsync(50, "MLB1");
        var pending = await RegisterAsync(40, "MLB2");
        await RegisterAsync(30, "MLB3", validFor: TimeSpan.FromMinutes(1));
        await PublishAsync();
        _host.Clock.Advance(TimeSpan.FromMinutes(2));

        var all = await _host.SendAsync(new CandidateGetWithPaginationQuery(PageSize: 50));
        all.Value.TotalCount.Should().Be(3);
        var sentDto = all.Value.Items.Single(c => c.Id == sent);
        sentDto.SentAt.Should().Be(PublisherHost.Start);
        sentDto.FailedAttempts.Should().Be(0);

        var pendingOnly = await _host.SendAsync(new CandidateGetWithPaginationQuery(PendingOnly: true));
        pendingOnly.Value.Items.Select(c => c.Id).Should().Equal(pending);

        var deliveries = await _host.SendAsync(new DeliveryGetWithPaginationQuery(Succeeded: true));
        deliveries.Value.Items.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            CandidateId = sent, Store = "mercadolivre", ProductExternalId = "MLB1", Channel = "whatsapp", MessageId = "MSG1",
            SentAt = PublisherHost.Start
        });
        (await _host.SendAsync(new DeliveryGetWithPaginationQuery(Succeeded: false))).Value.TotalCount.Should().Be(0);
    }
}
