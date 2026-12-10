using System.Reflection;
using Dapper;
using Microsoft.Extensions.Hosting;
using Promo.Collectors.Core.Application.Common.Behaviors;
using Promo.Collectors.Core.Application.Common.Mappings;
using Promo.Collectors.Core.Application.Configurations;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddCollectorsCoreServices(this IHostApplicationBuilder builder)
    {
        AddDapperTypeMaps();
        AddOptions(builder);
        AddValidators(builder.Services);
        AddMediatRServices(builder.Services);
    }

    private static void AddOptions(IHostApplicationBuilder builder)
    {
        builder.Services.Configure<CollectionOptions>(builder.Configuration.GetSection(CollectionOptions.SectionName));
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
