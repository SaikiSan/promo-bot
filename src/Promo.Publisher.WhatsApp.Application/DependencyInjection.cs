using System.Reflection;
using Dapper;
using Microsoft.Extensions.Hosting;
using Promo.Publisher.WhatsApp.Application.Common.Behaviors;
using Promo.Publisher.WhatsApp.Application.Common.Mappings;
using Promo.Publisher.WhatsApp.Application.Configurations;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddApplicationServices(this IHostApplicationBuilder builder)
    {
        AddDapperTypeMaps();
        builder.Services.Configure<PublisherOptions>(builder.Configuration.GetSection(PublisherOptions.SectionName));
        AddValidators(builder.Services);
        AddMediatRServices(builder.Services);
    }

    private static void AddValidators(IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(Assembly.GetExecutingAssembly(), includeInternalTypes: true);
    }

    private static void AddMediatRServices(IServiceCollection services)
    {
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(Assembly.GetExecutingAssembly());
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(UnhandledExceptionBehavior<,>));
            cfg.AddOpenBehavior(typeof(RequestLoggingBehavior<,>));
        });
    }

    private static void AddDapperTypeMaps()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        SqlMapper.RemoveTypeMap(typeof(DateTimeOffset));
        SqlMapper.AddTypeHandler(new DateTimeOffsetTypeHandler());
    }
}
