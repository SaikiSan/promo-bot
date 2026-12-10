using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;

/// <summary>Healthy only when the WhatsApp session of the Evolution instance is open.</summary>
public sealed class WhatsAppHealthCheck(IWhatsAppSender whatsApp) : IHealthCheck
{
    public const string Name = "whatsapp";
    public const string Tag = "whatsapp";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var connection = await whatsApp.GetConnectionAsync(cancellationToken);
        if (!connection.IsSuccess)
            return new HealthCheckResult(context.Registration.FailureStatus, string.Join("; ", connection.Errors));

        var data = new Dictionary<string, object> { ["instance"] = connection.Value.Instance, ["state"] = connection.Value.State };
        return connection.Value.IsConnected
            ? HealthCheckResult.Healthy("WhatsApp connected", data)
            : new HealthCheckResult(context.Registration.FailureStatus,
                $"WhatsApp session is '{connection.Value.State}'. Connect it with POST /whatsapp/connect.", data: data);
    }
}
