using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Promo.Collector.MercadoLivre.Infrastructure.Data;
using Promo.Collector.MercadoLivre.Infrastructure.Extensions;
using Promo.Collector.MercadoLivre.Infrastructure.Messaging;
using Microsoft.Extensions.Options;
using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre;
using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;
using Promo.Collector.MercadoLivre.Infrastructure.Jobs.Collection;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddInfrastructureServices(this IHostApplicationBuilder builder)
    {
        AddPersistence(builder);
        AddMessaging(builder.Services, builder.Configuration);
        AddRepositoriesServices(builder.Services);
        AddServices(builder.Services);
        AddMercadoLivre(builder.Services, builder.Configuration);
        AddJobs(builder.Services);
    }

    private static void AddPersistence(IHostApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("PromoDb");
        Guard.Against.NullOrWhiteSpace(connectionString, message: "Connection string 'PromoDb' not found.");

        var dataSource = DbContextSetup.BuildDataSource(connectionString);
        builder.Services.AddSingleton(dataSource);

        builder.Services.AddDbContext<MercadoLivreDbContext>(options => DbContextSetup.Configure(options, dataSource));

        builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        builder.Services.AddScoped<DbContextInitializer>();
    }

    private static void AddMessaging(IServiceCollection services, IConfiguration configuration)
    {
        services.AddCustomMassTransit(configuration);
        services.AddScoped<IMessagingService, MessagingService>();
    }

    private static void AddRepositoriesServices(IServiceCollection services)
    {
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.Scan(scan => scan
            .FromAssembliesOf(typeof(MercadoLivreDbContext))
            .AddClasses(classes => classes.Where(c => c.Name.EndsWith("Repository")), publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime());
    }

    private static void AddServices(IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
    }

    private static void AddMercadoLivre(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MercadoLivreOptions>(configuration.GetSection(MercadoLivreOptions.SectionName));

        services.AddSingleton<IMercadoLivreAuthService, MercadoLivreAuthService>();
        services.AddTransient<MercadoLivreAuthorizationDelegatingHandler>();

        // No automatic retry on the token endpoint: refresh tokens are single-use, a blind retry could burn one.
        services.AddHttpClient(MercadoLivreAuthService.HttpClientName, ConfigureApiClient);

        // Handlers run in registration order: resilience (retry with exponential backoff + jitter, honoring
        // Retry-After on 429, circuit breaker, timeouts) is the outer one, so every retry gets a fresh token.
        var apiClient = services.AddHttpClient<IStoreClient, MercadoLivreClient>(ConfigureApiClient);
        apiClient.AddStandardResilienceHandler(resilience =>
        {
            resilience.Retry.MaxRetryAttempts = 4;
            resilience.Retry.UseJitter = true;
            resilience.Retry.Delay = TimeSpan.FromSeconds(2);
        });
        apiClient.AddHttpMessageHandler<MercadoLivreAuthorizationDelegatingHandler>();

        static void ConfigureApiClient(IServiceProvider serviceProvider, HttpClient httpClient)
        {
            var settings = serviceProvider.GetRequiredService<IOptions<MercadoLivreOptions>>().Value;
            if (Uri.TryCreate(settings.ApiBaseUrl, UriKind.Absolute, out var baseAddress))
                httpClient.BaseAddress = baseAddress;
            httpClient.Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds * 3);
            httpClient.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        }
    }

    private static void AddJobs(IServiceCollection services)
    {
        services.AddHostedService<CollectionWorker>();
    }
}
