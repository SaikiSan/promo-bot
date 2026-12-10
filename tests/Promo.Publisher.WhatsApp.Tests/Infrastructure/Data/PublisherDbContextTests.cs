using Microsoft.EntityFrameworkCore;
using Npgsql;
using Promo.Publisher.WhatsApp.Domain.Candidates;
using Promo.Publisher.WhatsApp.Domain.Deliveries;
using Promo.Publisher.WhatsApp.Infrastructure.Data;
using Promo.Publisher.WhatsApp.Infrastructure.Data.Configurations;
using Testcontainers.PostgreSql;

namespace Promo.Publisher.WhatsApp.Tests.Infrastructure.Data;

[TestFixture]
[Category("Integration")]
public class PublisherDbContextTests
{
    private PostgreSqlContainer _postgres = null!;
    private NpgsqlDataSource _dataSource = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _postgres = new PostgreSqlBuilder().WithImage("postgres:17-alpine").Build();
        await _postgres.StartAsync();
        _dataSource = DbContextSetup.BuildDataSource(_postgres.GetConnectionString());

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _dataSource.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private PublisherDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<PublisherDbContext>();
        DbContextSetup.Configure(options, _dataSource);
        return new PublisherDbContext(options.Options);
    }

    private static Candidate NewCandidate(long promotionId) => Candidate.Create(
        "mercadolivre", promotionId, "MLB123", 42.5m, "mensagem", null, "https://link",
        DateTimeOffset.UtcNow.AddHours(2), DateTimeOffset.UtcNow).Value;

    [Test]
    public async Task Candidate_ShouldBeUniqueByStoreAndPromotionId()
    {
        await using (var context = CreateContext())
        {
            context.Candidates.Add(NewCandidate(1));
            await context.SaveChangesAsync();
        }

        await using var duplicate = CreateContext();
        duplicate.Candidates.Add(NewCandidate(1));

        var act = () => duplicate.SaveChangesAsync();

        (await act.Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be(CandidateConfiguration.StorePromotionUniqueIndex);
    }

    [Test]
    public async Task Delivery_ShouldPersistSuccessAndFailure()
    {
        var candidate = NewCandidate(2);

        await using (var context = CreateContext())
        {
            context.Candidates.Add(candidate);
            await context.SaveChangesAsync();

            context.Deliveries.Add(Delivery.Failure(candidate.Id, "timeout", DateTimeOffset.UtcNow));
            context.Deliveries.Add(Delivery.Success(candidate.Id, "3EB0ABC", DateTimeOffset.UtcNow));
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var deliveries = await context.Deliveries.Where(d => d.CandidateId == candidate.Id).OrderBy(d => d.Id).ToListAsync();

            deliveries.Should().HaveCount(2);
            deliveries.Should().OnlyContain(d => d.Channel == Delivery.WhatsAppChannel);
            deliveries[0].Succeeded.Should().BeFalse();
            deliveries[1].MessageId.Should().Be("3EB0ABC");
        }
    }
}
