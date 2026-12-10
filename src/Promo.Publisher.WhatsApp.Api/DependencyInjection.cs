using System.Diagnostics;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Promo.Publisher.WhatsApp.Infrastructure.Data;
using Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddWebServices(this IHostApplicationBuilder builder)
    {
        AddApiBaseServices(builder);
        AddApiHealthChecks(builder);
        AddApiProblemDetails(builder);
    }

    private static void AddApiBaseServices(IHostApplicationBuilder builder)
    {
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        builder.Services.AddExceptionHandler<CustomExceptionHandler>();
        builder.Services.AddEndpointsApiExplorer();
    }

    private static void AddApiHealthChecks(IHostApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks()
            .AddDbContextCheck<PublisherDbContext>()
            .AddCheck<WhatsAppHealthCheck>(WhatsAppHealthCheck.Name, HealthStatus.Degraded, [WhatsAppHealthCheck.Tag], TimeSpan.FromSeconds(10));
    }

    private static void AddApiProblemDetails(IHostApplicationBuilder builder)
    {
        builder.Services.AddProblemDetails(options =>
        {
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Instance =
                    $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";

                context.ProblemDetails.Extensions.TryAdd("requestId", context.HttpContext.TraceIdentifier);

                Activity? activity = context.HttpContext.Features.Get<IHttpActivityFeature>()?.Activity;
                context.ProblemDetails.Extensions.TryAdd("traceId", activity?.Id);
            };
        });
    }
}
