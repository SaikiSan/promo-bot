using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;

public sealed record WhatsAppQrCode(string Instance, string State, string? Code, string? Base64Png, string? PairingCode);

/// <summary>Session management used by the API (connect with QR code, list groups).</summary>
public interface IWhatsAppSessionService
{
    /// <summary>Creates the instance when missing and returns the QR code to scan (null fields when already connected).</summary>
    Task<Result<WhatsAppQrCode>> ConnectAsync(CancellationToken cancellationToken);
    Task<Result<IReadOnlyList<WhatsAppGroup>>> ListGroupsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Evolution API v2 client. Response shapes checked against evoapicloud/evolution-api:v2.3.7:
/// connectionState → {"instance":{"instanceName","state"}} (state: open | connecting | close), 404 when the instance does not exist;
/// connect → {"code","base64","pairingCode","count"}; errors → {"status","error","response":{"message":[...]}}.
/// </summary>
internal sealed class EvolutionClient(
    HttpClient httpClient,
    IOptions<EvolutionOptions> options,
    ILogger<EvolutionClient> logger) : IWhatsAppSender, IWhatsAppSessionService
{
    public const string NotCreatedState = "not_created";

    private readonly EvolutionOptions _settings = options.Value;

    private string Instance => Uri.EscapeDataString(_settings.Instance);

    public async Task<Result<WhatsAppConnection>> GetConnectionAsync(CancellationToken cancellationToken)
    {
        var response = await SendRequestAsync(HttpMethod.Get, $"instance/connectionState/{Instance}", null, cancellationToken);
        if (!response.IsSuccess)
            return Result.Unavailable(response.Errors.ToArray());

        var (status, body) = response.Value;
        if (status == HttpStatusCode.NotFound)
            return Result.Success(new WhatsAppConnection(_settings.Instance, NotCreatedState));
        if ((int)status >= 400)
            return Result.Unavailable(ErrorFrom(status, body));

        var state = body.TryGetProperty("instance", out var instance) && instance.TryGetProperty("state", out var s)
            ? s.GetString() ?? "unknown"
            : "unknown";
        return Result.Success(new WhatsAppConnection(_settings.Instance, state));
    }

    public async Task<Result<string?>> SendAsync(string caption, string? imageUrl, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.GroupJid))
            return Result.Error("Evolution:GroupJid is not configured (list the groups with GET /whatsapp/groups).");

        var (path, payload) = string.IsNullOrWhiteSpace(imageUrl)
            ? ($"message/sendText/{Instance}", (object)new { number = _settings.GroupJid, text = caption })
            : ($"message/sendMedia/{Instance}", new
            {
                number = _settings.GroupJid,
                mediatype = "image",
                mimetype = "image/jpeg",
                caption,
                media = imageUrl,
                fileName = "promo.jpg"
            });

        var response = await SendRequestAsync(HttpMethod.Post, path, payload, cancellationToken);
        if (!response.IsSuccess)
            return Result.Error(string.Join("; ", response.Errors));

        var (status, body) = response.Value;
        if ((int)status >= 400)
            return Result.Error(ErrorFrom(status, body));

        return Result.Success<string?>(ReadMessageId(body));
    }

    public async Task<Result<WhatsAppQrCode>> ConnectAsync(CancellationToken cancellationToken)
    {
        var connection = await GetConnectionAsync(cancellationToken);
        if (!connection.IsSuccess)
            return Result.Unavailable(connection.Errors.ToArray());
        if (connection.Value.IsConnected)
            return Result.Success(new WhatsAppQrCode(_settings.Instance, connection.Value.State, null, null, null));

        if (connection.Value.State == NotCreatedState)
        {
            var created = await SendRequestAsync(HttpMethod.Post, "instance/create",
                new { instanceName = _settings.Instance, integration = "WHATSAPP-BAILEYS", qrcode = true }, cancellationToken);
            if (!created.IsSuccess)
                return Result.Unavailable(created.Errors.ToArray());
            if ((int)created.Value.Status >= 400)
                return Result.Error(ErrorFrom(created.Value.Status, created.Value.Body));
            logger.LogInformation("Instância {Instance} criada na Evolution API", _settings.Instance);
        }

        var response = await SendRequestAsync(HttpMethod.Get, $"instance/connect/{Instance}", null, cancellationToken);
        if (!response.IsSuccess)
            return Result.Unavailable(response.Errors.ToArray());

        var (status, body) = response.Value;
        if ((int)status >= 400)
            return Result.Error(ErrorFrom(status, body));

        return Result.Success(new WhatsAppQrCode(
            _settings.Instance,
            "connecting",
            GetString(body, "code"),
            GetString(body, "base64"),
            GetString(body, "pairingCode")));
    }

    public async Task<Result<IReadOnlyList<WhatsAppGroup>>> ListGroupsAsync(CancellationToken cancellationToken)
    {
        var response = await SendRequestAsync(HttpMethod.Get, $"group/fetchAllGroups/{Instance}?getParticipants=false", null, cancellationToken);
        if (!response.IsSuccess)
            return Result.Unavailable(response.Errors.ToArray());

        var (status, body) = response.Value;
        if ((int)status >= 400)
            return Result.Error(ErrorFrom(status, body));

        IReadOnlyList<WhatsAppGroup> groups = body.ValueKind != JsonValueKind.Array
            ? []
            : body.EnumerateArray()
                .Select(g => new WhatsAppGroup(GetString(g, "id") ?? "", GetString(g, "subject") ?? ""))
                .Where(g => g.Jid.Length > 0)
                .OrderBy(g => g.Subject, StringComparer.OrdinalIgnoreCase)
                .ToList();
        return Result.Success(groups);
    }

    internal static string? ReadMessageId(JsonElement body)
        => body.ValueKind == JsonValueKind.Object && body.TryGetProperty("key", out var key) ? GetString(key, "id") : null;

    internal static string ErrorFrom(HttpStatusCode status, JsonElement body)
    {
        var detail = body.ValueKind == JsonValueKind.Object
                     && body.TryGetProperty("response", out var response)
                     && response.ValueKind == JsonValueKind.Object
                     && response.TryGetProperty("message", out var message)
            ? message.ValueKind == JsonValueKind.Array
                ? string.Join("; ", message.EnumerateArray().Select(m => m.ValueKind == JsonValueKind.String ? m.GetString() : m.GetRawText()))
                : message.ToString()
            : body.ValueKind == JsonValueKind.Undefined ? "" : body.GetRawText();

        if (detail.Length > 500)
            detail = detail[..500];
        return $"Evolution API {(int)status}: {detail}";
    }

    private static string? GetString(JsonElement element, string property)
        => element.ValueKind == JsonValueKind.Object
           && element.TryGetProperty(property, out var value)
           && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private async Task<Result<(HttpStatusCode Status, JsonElement Body)>> SendRequestAsync(
        HttpMethod method, string path, object? payload, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(method, path);
            if (payload is not null)
                request.Content = JsonContent.Create(payload);

            using var response = await httpClient.SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);

            JsonElement body = default;
            if (!string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    body = JsonDocument.Parse(text).RootElement.Clone();
                }
                catch (JsonException)
                {
                    body = JsonSerializer.SerializeToElement(text);
                }
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                logger.LogError("Evolution API recusou a chave (401): confira Evolution:ApiKey / EVOLUTION_API_KEY");

            return Result.Success((response.StatusCode, body));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Evolution API indisponível em {Path}: {Message}", path, ex.Message);
            return Result.Unavailable($"Evolution API unreachable: {ex.Message}");
        }
    }
}
