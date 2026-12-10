namespace Promo.Publisher.WhatsApp.Domain.Deliveries;

/// <summary>One send attempt of a candidate to a channel, successful (MessageId) or not (Error).</summary>
public class Delivery : BaseEntity
{
    public const string WhatsAppChannel = "whatsapp";
    public const int ChannelMaxLength = 20;
    public const int MessageIdMaxLength = 100;

    public long CandidateId { get; set; }
    public string Channel { get; set; } = WhatsAppChannel;
    public DateTimeOffset SentAt { get; set; }
    /// <summary>Message id returned by the channel (Evolution API) when the send succeeded.</summary>
    public string? MessageId { get; set; }
    public string? Error { get; set; }

    public bool Succeeded => Error is null;

    public static Delivery Success(long candidateId, string? messageId, DateTimeOffset sentAt, string channel = WhatsAppChannel)
        => new()
        {
            CandidateId = candidateId,
            Channel = channel,
            SentAt = sentAt.ToUniversalTime(),
            MessageId = messageId is { Length: > MessageIdMaxLength } ? messageId[..MessageIdMaxLength] : messageId
        };

    public static Delivery Failure(long candidateId, string error, DateTimeOffset sentAt, string channel = WhatsAppChannel)
        => new()
        {
            CandidateId = candidateId,
            Channel = channel,
            SentAt = sentAt.ToUniversalTime(),
            Error = string.IsNullOrWhiteSpace(error) ? "Unknown error" : error
        };
}
