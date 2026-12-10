using Promo.Publisher.WhatsApp.Application.Common.Interfaces;
using Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;

namespace Promo.Publisher.WhatsApp.Api.Endpoints;

/// <summary>
/// WhatsApp session (Evolution API): POST /whatsapp/connect creates the instance and returns the QR code;
/// GET /whatsapp/qrcode shows it as an image to scan in WhatsApp → Linked devices; GET /whatsapp/groups lists the
/// group JIDs for Evolution:GroupJid.
/// </summary>
public static class WhatsAppEndpoints
{
    public static void WhatsAppMapEndpoints(this IEndpointRouteBuilder app)
    {
        var route = app.MapGroup("/whatsapp").WithTags("WhatsApp").WithOpenApi();

        route.MapGet("status", Status)
            .Produces<ApiResponse<WhatsAppConnection>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<WhatsAppConnection>>(StatusCodes.Status503ServiceUnavailable)
            .WithSummary("State of the WhatsApp session (open = connected)");

        route.MapPost("connect", Connect)
            .Produces<ApiResponse<WhatsAppQrCode>>(StatusCodes.Status200OK)
            .WithSummary("Create the instance if needed and return the QR code (base64 PNG)");

        route.MapGet("qrcode", QrCode)
            .Produces(StatusCodes.Status200OK, contentType: "image/png")
            .Produces<ApiResponse<WhatsAppQrCode>>(StatusCodes.Status409Conflict)
            .WithSummary("QR code as an image, to open in the browser and scan");

        route.MapGet("groups", Groups)
            .Produces<ApiResponse<IReadOnlyList<WhatsAppGroup>>>(StatusCodes.Status200OK)
            .WithSummary("Groups of the connected number, with their JIDs");
    }

    public static async Task<IHttpResult> Status(IWhatsAppSender whatsApp, CancellationToken cancellationToken)
        => (await whatsApp.GetConnectionAsync(cancellationToken)).ToApiResult();

    public static async Task<IHttpResult> Connect(IWhatsAppSessionService session, CancellationToken cancellationToken)
        => (await session.ConnectAsync(cancellationToken)).ToApiResult();

    public static async Task<IHttpResult> QrCode(IWhatsAppSessionService session, CancellationToken cancellationToken)
    {
        var qr = await session.ConnectAsync(cancellationToken);
        if (!qr.IsSuccess)
            return qr.ToApiResult();

        const string prefix = "base64,";
        var base64 = qr.Value.Base64Png;
        var start = base64?.IndexOf(prefix, StringComparison.Ordinal) ?? -1;
        if (base64 is null)
            return Results.Conflict(new ApiResponse<WhatsAppQrCode>
            {
                Success = false,
                Message = qr.Value.State == "open" ? "WhatsApp is already connected." : "No QR code available yet, try again in a few seconds.",
                Data = qr.Value
            });

        var bytes = Convert.FromBase64String(start >= 0 ? base64[(start + prefix.Length)..] : base64);
        return Results.File(bytes, "image/png");
    }

    public static async Task<IHttpResult> Groups(IWhatsAppSessionService session, CancellationToken cancellationToken)
        => (await session.ListGroupsAsync(cancellationToken)).ToApiResult();
}
