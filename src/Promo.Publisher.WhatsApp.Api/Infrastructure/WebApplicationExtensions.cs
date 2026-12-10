using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Promo.Publisher.WhatsApp.Api.Endpoints;
using Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;

namespace Promo.Publisher.WhatsApp.Api.Infrastructure;

public static class WebApplicationExtensions
{
    public static WebApplication MapEndpoints(this WebApplication app)
    {
        app.CandidateMapEndpoints();
        app.WhatsAppMapEndpoints();

        // /health stays 200 while WhatsApp is disconnected (Degraded), so the container is not restarted for it;
        // /health/whatsapp answers 503 until the session is open.
        app.MapHealthChecks("/health/whatsapp", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(WhatsAppHealthCheck.Tag),
            ResultStatusCodes =
            {
                [HealthStatus.Healthy] = StatusCodes.Status200OK,
                [HealthStatus.Degraded] = StatusCodes.Status503ServiceUnavailable,
                [HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable
            },
            ResponseWriter = WriteJsonAsync
        });

        return app;
    }

    private static Task WriteJsonAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString(), description = e.Value.Description, data = e.Value.Data })
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonSerializerOptions.Web));
    }
}
