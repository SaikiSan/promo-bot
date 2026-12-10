using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Promo.Publisher.WhatsApp.Infrastructure.Data;
using Microsoft.Extensions.Options;
using Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;
using Promo.Publisher.WhatsApp.Infrastructure.Extensions;
using Promo.Publisher.WhatsApp.Infrastructure.Jobs.Publishing;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddInfrastructureServices(this IHostApplicationBuilder builder)
    {
        AddPersistence(builder);
        AddMessaging(builder.Services, builder.Configuration);
        AddRepositoriesServices(builder.Services);
        AddServices(builder.Services);
        AddEvolution(builder.Services, builder.Configuration);
        AddJobs(builder.Services);
    }

    private static void AddPersistence(IHostApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("PromoDb");
        Guard.Against.NullOrWhiteSpace(connectionString, message: "Connection string 'PromoDb' not found.");

        var dataSource = DbContextSetup.BuildDataSource(connectionString);
        builder.Services.AddSingleton(dataSource);

        builder.Services.AddDbContext<PublisherDbContext>(options => DbContextSetup.Configure(options, dataSource));

        builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        builder.Services.AddScoped<DbContextInitializer>();
    }

    private static void AddMessaging(IServiceCollection services, IConfiguration configuration)
    {
        services.AddCustomMassTransit(configuration);
    }

    private static void AddRepositoriesServices(IServiceCollection services)
    {
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.Scan(scan => scan
            .FromAssembliesOf(typeof(PublisherDbContext))
            .AddClasses(classes => classes.Where(c => c.Name.EndsWith("Repository")), publicOnly: false)
            .AsImplementedInterfaces()
            .WithScopedLifetime());
    }

    private static void AddServices(IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
    }

    private static void AddEvolution(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EvolutionOptions>(configuration.GetSection(EvolutionOptions.SectionName));
        services.AddTransient<EvolutionApiKeyHandler>();

        // No automatic retry: a send that timed out may still have reached the group, and a retry would post it twice.
        // Failed sends are recorded in deliveries and retried by the job (Publisher:MaxAttemptsPerCandidate).
        services.AddHttpClient<EvolutionClient>((serviceProvider, httpClient) =>
            {
                var settings = serviceProvider.GetRequiredService<IOptions<EvolutionOptions>>().Value;
                httpClient.BaseAddress = new Uri(settings.BaseUrl.EndsWith('/') ? settings.BaseUrl : settings.BaseUrl + "/");
                httpClient.Timeout = TimeSpan.FromSeconds(settings.TimeoutSeconds);
            })
            .AddHttpMessageHandler<EvolutionApiKeyHandler>();

        services.AddTransient<IWhatsAppSender>(sp => sp.GetRequiredService<EvolutionClient>());
        services.AddTransient<IWhatsAppSessionService>(sp => sp.GetRequiredService<EvolutionClient>());
    }

    private static void AddJobs(IServiceCollection services)
    {
        services.AddHostedService<PublishingWorker>();
    }
}
