namespace Promo.Publisher.WhatsApp.Domain.Candidates;

/// <summary>
/// A promotion received from a collector (PromotionFound) that may be sent to the group.
/// Unique by (Store, PromotionId), so consuming the same event twice is idempotent.
/// </summary>
public class Candidate : BaseEntity
{
    public const int StoreMaxLength = 20;
    public const int ProductExternalIdMaxLength = 50;

    public required string Store { get; set; }
    /// <summary>Id of the promotion in the collector's schema.</summary>
    public long PromotionId { get; set; }
    public required string ProductExternalId { get; set; }
    public decimal Score { get; set; }
    public required string Message { get; set; }
    public string? ImageUrl { get; set; }
    public required string AffiliateLink { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }

    public static Result<Candidate> Create(
        string store,
        long promotionId,
        string productExternalId,
        decimal score,
        string message,
        string? imageUrl,
        string affiliateLink,
        DateTimeOffset expiresAt,
        DateTimeOffset receivedAt)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrWhiteSpace(store) || store.Length > StoreMaxLength)
            errors.Add(CandidateErrors.InvalidStore.ToValidationError());
        if (promotionId <= 0)
            errors.Add(CandidateErrors.InvalidPromotionId.ToValidationError());
        if (string.IsNullOrWhiteSpace(productExternalId) || productExternalId.Length > ProductExternalIdMaxLength)
            errors.Add(CandidateErrors.InvalidProductExternalId.ToValidationError());
        if (string.IsNullOrWhiteSpace(message))
            errors.Add(CandidateErrors.InvalidMessage.ToValidationError());
        if (string.IsNullOrWhiteSpace(affiliateLink))
            errors.Add(CandidateErrors.InvalidAffiliateLink.ToValidationError());

        if (errors.Count != 0)
            return Result.Invalid(errors);

        return Result.Success(new Candidate
        {
            Store = store.Trim(),
            PromotionId = promotionId,
            ProductExternalId = productExternalId.Trim(),
            Score = score,
            Message = message,
            ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim(),
            AffiliateLink = affiliateLink.Trim(),
            // timestamptz only accepts UTC: events from other services may carry any offset.
            ExpiresAt = expiresAt.ToUniversalTime(),
            ReceivedAt = receivedAt.ToUniversalTime()
        });
    }

    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;
}
