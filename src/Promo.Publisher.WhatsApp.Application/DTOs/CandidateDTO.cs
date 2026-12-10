namespace Promo.Publisher.WhatsApp.Application.DTOs;

public record CandidateDTO
{
    public long Id { get; init; }
    public string Store { get; init; } = "";
    public long PromotionId { get; init; }
    public string ProductExternalId { get; init; } = "";
    public decimal Score { get; init; }
    public string Message { get; init; } = "";
    public string? ImageUrl { get; init; }
    public string AffiliateLink { get; init; } = "";
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset ReceivedAt { get; init; }
    public int FailedAttempts { get; init; }
    public DateTimeOffset? SentAt { get; init; }
}

public record DeliveryDTO
{
    public long Id { get; init; }
    public long CandidateId { get; init; }
    public string Store { get; init; } = "";
    public string ProductExternalId { get; init; } = "";
    public string Channel { get; init; } = "";
    public DateTimeOffset SentAt { get; init; }
    public string? MessageId { get; init; }
    public string? Error { get; init; }
}
