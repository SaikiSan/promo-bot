using System.Diagnostics;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Features;
using Promo.Collector.MercadoLivre.Infrastructure.Data;

namespace Microsoft.Extensions.DependencyInjection;

public static class DependencyInjection
{
    public static void AddWebServices(this IHostApplicationBuilder builder)
    {
        AddApiBaseServices(builder);
        AddApiCors(builder);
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

    /// <summary>
    /// When the OAuth redirect URI is an external page (ex.: GitHub Pages), that page posts the code to
    /// /auth/mercadolivre/code from the browser. Only that page's origin is allowed, and only on that endpoint.
    /// </summary>
    private static void AddApiCors(IHostApplicationBuilder builder)
    {
        var origin = OAuthCallbackCors.OriginOf(builder.Configuration["MercadoLivre:RedirectUri"]);

        builder.Services.AddCors(options => options.AddPolicy(OAuthCallbackCors.PolicyName, policy =>
        {
            if (origin is not null)
            {
                policy.WithOrigins(origin).WithMethods("POST").WithHeaders("Content-Type");
            }
        }));
    }

    private static void AddApiHealthChecks(IHostApplicationBuilder builder)
    {
        builder.Services.AddHealthChecks()
            .AddDbContextCheck<MercadoLivreDbContext>();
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
