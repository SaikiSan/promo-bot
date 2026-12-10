using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Promo.Collector.MercadoLivre.Infrastructure.Data;
using Promo.Collectors.Core.Application.Common.Interfaces;
using Testcontainers.PostgreSql;

namespace Promo.Collector.MercadoLivre.Tests._Shared;

/// <summary>
/// The real collector composition (Core + ML Infrastructure, same DI as the API) over a Postgres container,
/// with a fake store, a capturing message bus, a fake OAuth server and a controllable clock.
/// The host is built but not started (no RabbitMQ, no background job).
/// </summary>
public sealed class CollectorHost : IAsyncDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres;
    private readonly IHost _host;

    public FakeStoreClient Store { get; } = new();
    public CapturingMessagingService Bus { get; } = new();
    public FakeTimeProvider Clock { get; } = new(Start);
    public FakeHttpMessageHandler AuthHttp { get; } = new();
    public IServiceProvider Services => _host.Services;

    private CollectorHost(PostgreSqlContainer postgres, Dictionary<string, string?>? settings)
    {
        _postgres = postgres;

        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:PromoDb"] = postgres.GetConnectionString(),
            ["RabbitMq:Host"] = "localhost",
            ["Collection:Enabled"] = "false",
            ["Collection:Filters:MinPrice"] = "10",
            ["Collection:Filters:BlockedWords:0"] = "kit",
            ["Collection:Categories:0:Name"] = "bases",
            ["Collection:Categories:0:SearchTerms:0"] = "base liquida",
            ["Collection:Categories:0:SearchTerms:1"] = "base matte",
            ["MercadoLivre:ClientId"] = "client-id",
            ["MercadoLivre:ClientSecret"] = "client-secret",
            ["MercadoLivre:RedirectUri"] = "http://localhost/callback",
        });
        if (settings is not null)
            builder.Configuration.AddInMemoryCollection(settings);

        builder.AddCollectorsCoreServices();
        builder.AddInfrastructureServices();

        builder.Services.RemoveAll<IStoreClient>();
        builder.Services.AddSingleton<IStoreClient>(Store);
        builder.Services.RemoveAll<IMessagingService>();
        builder.Services.AddSingleton<IMessagingService>(Bus);
        builder.Services.RemoveAll<TimeProvider>();
        builder.Services.AddSingleton<TimeProvider>(Clock);
        builder.Services.AddHttpClient("MercadoLivreAuth").ConfigurePrimaryHttpMessageHandler(() => AuthHttp);

        _host = builder.Build();
    }

    public static async Task<CollectorHost> StartAsync(Dictionary<string, string?>? settings = null)
    {
        var postgres = new PostgreSqlBuilder().WithImage("postgres:17-alpine").Build();
        await postgres.StartAsync();

        var host = new CollectorHost(postgres, settings);
        await host.WithDbAsync(db => db.Database.MigrateAsync());
        return host;
    }

    public async Task<T> SendAsync<T>(IRequest<T> request)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    public async Task<T> WithDbAsync<T>(Func<MercadoLivreDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<MercadoLivreDbContext>());
    }

    public Task WithDbAsync(Func<MercadoLivreDbContext, Task> action)
        => WithDbAsync(async db => { await action(db); return true; });

    public async ValueTask DisposeAsync()
    {
        _host.Dispose();
        await _postgres.DisposeAsync();
    }
}
