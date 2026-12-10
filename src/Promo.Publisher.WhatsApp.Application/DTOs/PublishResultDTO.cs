namespace Promo.Publisher.WhatsApp.Application.DTOs;

public enum PublishOutcome
{
    Sent,
    Failed,
    QuietHours,
    DailyLimitReached,
    NothingToSend,
    WhatsAppDisconnected
}

public record PublishResultDTO(
    PublishOutcome Outcome,
    long? CandidateId = null,
    long? DeliveryId = null,
    string? MessageId = null,
    string? Error = null);
