namespace Promo.Publisher.WhatsApp.Application.Common.Interfaces;

public sealed record WhatsAppConnection(string Instance, string State)
{
    public bool IsConnected => string.Equals(State, "open", StringComparison.OrdinalIgnoreCase);
}

public sealed record WhatsAppGroup(string Jid, string Subject);

/// <summary>Sends messages to the configured WhatsApp group (Evolution API).</summary>
public interface IWhatsAppSender
{
    Task<Result<WhatsAppConnection>> GetConnectionAsync(CancellationToken cancellationToken);

    /// <summary>Sends the image with the caption, or only the text when there is no image. Returns the message id.</summary>
    Task<Result<string?>> SendAsync(string caption, string? imageUrl, CancellationToken cancellationToken);
}
