using Ardalis.Result;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Promo.Publisher.WhatsApp.Application.Common.Interfaces;
using Promo.Publisher.WhatsApp.Infrastructure.Data;
using Testcontainers.PostgreSql;

namespace Promo.Publisher.WhatsApp.Tests._Shared;

/// <summary>The real publisher composition over a Postgres container, with a fake WhatsApp and a controllable clock.</summary>
public sealed class PublisherHost : IAsyncDisposable
{
    /// <summary>2026-11-20 15:00 UTC = 12:00 in São Paulo (UTC-3).</summary>
    public static readonly DateTimeOffset Start = new(2026, 11, 20, 15, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres;
    private readonly IHost _host;

    public FakeWhatsApp WhatsApp { get; } = new();
    public TestClock Clock { get; } = new(Start);
    public IServiceProvider Services => _host.Services;

    private PublisherHost(PostgreSqlContainer postgres, Dictionary<string, string?>? settings)
    {
        _postgres = postgres;

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:PromoDb"] = postgres.GetConnectionString(),
            ["RabbitMq:Host"] = "localhost",
            ["Publisher:Enabled"] = "false",
            ["Publisher:ProductCooldownHours"] = "24",
            ["Publisher:MaxAttemptsPerCandidate"] = "2",
            ["Publisher:TimeZone"] = "America/Sao_Paulo",
            ["Publisher:Schedule:QuietStartHour"] = "23",
            ["Publisher:Schedule:QuietEndHour"] = "7",
            ["Publisher:Schedule:DailyLimit"] = "3",
        });
        if (settings is not null)
            builder.Configuration.AddInMemoryCollection(settings);

        builder.AddApplicationServices();
        builder.AddInfrastructureServices();

        builder.Services.RemoveAll<IWhatsAppSender>();
        builder.Services.AddSingleton<IWhatsAppSender>(WhatsApp);
        builder.Services.RemoveAll<TimeProvider>();
        builder.Services.AddSingleton<TimeProvider>(Clock);

        _host = builder.Build();
    }

    public static async Task<PublisherHost> StartAsync(Dictionary<string, string?>? settings = null)
    {
        var postgres = new PostgreSqlBuilder().WithImage("postgres:17-alpine").Build();
        await postgres.StartAsync();

        var host = new PublisherHost(postgres, settings);
        await host.WithDbAsync(db => db.Database.MigrateAsync());
        return host;
    }

    public async Task<T> SendAsync<T>(IRequest<T> request)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    public async Task<T> WithDbAsync<T>(Func<PublisherDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<PublisherDbContext>());
    }

    public Task WithDbAsync(Func<PublisherDbContext, Task> action)
        => WithDbAsync(async db => { await action(db); return true; });

    /// <summary>Removes all candidates and deliveries (between tests).</summary>
    public Task ResetAsync() => WithDbAsync(db => db.Database.ExecuteSqlRawAsync("TRUNCATE publisher.deliveries, publisher.candidates RESTART IDENTITY"));

    public async ValueTask DisposeAsync()
    {
        _host.Dispose();
        await _postgres.DisposeAsync();
    }
}

public sealed class FakeWhatsApp : IWhatsAppSender
{
    private int _next;

    public string State { get; set; } = "open";
    public string? FailWith { get; set; }
    public List<(string Caption, string? ImageUrl)> Sent { get; } = [];

    public void Reset()
    {
        State = "open";
        FailWith = null;
        Sent.Clear();
        _next = 0;
    }

    public Task<Result<WhatsAppConnection>> GetConnectionAsync(CancellationToken cancellationToken)
        => Task.FromResult(Result.Success(new WhatsAppConnection("test", State)));

    public Task<Result<string?>> SendAsync(string caption, string? imageUrl, CancellationToken cancellationToken)
    {
        if (FailWith is not null)
            return Task.FromResult(Result<string?>.Error(FailWith));

        Sent.Add((caption, imageUrl));
        return Task.FromResult(Result.Success<string?>($"MSG{++_next}"));
    }
}

/// <summary>A clock the tests can move freely (forward or back).</summary>
public sealed class TestClock(DateTimeOffset now) : TimeProvider
{
    private DateTimeOffset _now = now.ToUniversalTime();

    public override DateTimeOffset GetUtcNow() => _now;
    public void SetUtcNow(DateTimeOffset value) => _now = value.ToUniversalTime();
    public void Advance(TimeSpan delta) => _now += delta;
}
