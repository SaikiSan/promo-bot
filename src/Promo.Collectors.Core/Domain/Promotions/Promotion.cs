namespace Promo.Collectors.Core.Domain.Promotions;

/// <summary>
/// A detected deal for a product. Created without an affiliate link (status AwaitingLink);
/// becomes Sent once the link is set and the PromotionFound event is published.
/// </summary>
public class Promotion : BaseEntity
{
    public const int CouponCodeMaxLength = 50;
    public const int EventNameMaxLength = 50;

    public long ProductId { get; set; }
    /// <summary>Reference price: 30-day median, or the store's "from" price when there is no history.</summary>
    public decimal OriginalValue { get; set; }
    /// <summary>Lowest effective price.</summary>
    public decimal FinalValue { get; set; }
    public decimal? PixValue { get; set; }
    /// <summary>Computed by the database: ROUND(100 * (1 - final_value / original_value), 2).</summary>
    public decimal DiscountPct { get; private set; }
    public List<DiscountType> DiscountTypes { get; set; } = [];
    public string? CouponCode { get; set; }
    /// <summary>Event name when <see cref="DiscountType.SeasonalEvent"/> (e.g. "Black Friday").</summary>
    public string? EventName { get; set; }
    /// <summary>Null = no interest-free installments.</summary>
    public short? InterestFreeInstallments { get; set; }
    /// <summary>Null while the affiliate link has not been generated.</summary>
    public string? AffiliateLink { get; set; }
    /// <summary>WhatsApp message, written by the collector.</summary>
    public required string Message { get; set; }
    public decimal Score { get; set; }
    public PromotionStatus Status { get; set; } = PromotionStatus.AwaitingLink;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }

    public static Result<Promotion> Create(
        long productId,
        decimal originalValue,
        decimal finalValue,
        decimal? pixValue,
        IEnumerable<DiscountType> discountTypes,
        string? couponCode,
        string? eventName,
        short? interestFreeInstallments,
        string message,
        decimal score,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt)
    {
        var types = discountTypes.Distinct().ToList();
        var errors = new List<ValidationError>();

        if (originalValue <= 0)
            errors.Add(PromotionErrors.InvalidOriginalValue.ToValidationError());
        if (finalValue <= 0)
            errors.Add(PromotionErrors.InvalidFinalValue.ToValidationError());
        if (pixValue is <= 0)
            errors.Add(PromotionErrors.InvalidPixValue.ToValidationError());
        if (types.Count == 0)
            errors.Add(PromotionErrors.MissingDiscountType.ToValidationError());
        if (couponCode is { Length: > CouponCodeMaxLength })
            errors.Add(PromotionErrors.InvalidCouponCode.ToValidationError());
        if (eventName is { Length: > EventNameMaxLength })
            errors.Add(PromotionErrors.InvalidEventName.ToValidationError());
        if (interestFreeInstallments is <= 0)
            errors.Add(PromotionErrors.InvalidInstallments.ToValidationError());
        if (string.IsNullOrWhiteSpace(message))
            errors.Add(PromotionErrors.InvalidMessage.ToValidationError());
        if (expiresAt <= createdAt)
            errors.Add(PromotionErrors.InvalidExpiration.ToValidationError());

        if (errors.Count != 0)
            return Result.Invalid(errors);

        return Result.Success(new Promotion
        {
            ProductId = productId,
            OriginalValue = originalValue,
            FinalValue = finalValue,
            PixValue = pixValue,
            DiscountTypes = types,
            CouponCode = string.IsNullOrWhiteSpace(couponCode) ? null : couponCode.Trim(),
            EventName = string.IsNullOrWhiteSpace(eventName) ? null : eventName.Trim(),
            InterestFreeInstallments = interestFreeInstallments,
            Message = message,
            Score = score,
            Status = PromotionStatus.AwaitingLink,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt
        });
    }

    /// <summary>Sets the affiliate link and the message regenerated with it; the promotion becomes Sent.</summary>
    public Result SetAffiliateLink(string affiliateLink, string message)
    {
        if (Status != PromotionStatus.AwaitingLink)
            return Result.Invalid(PromotionErrors.NotAwaitingLink.ToValidationError());
        if (string.IsNullOrWhiteSpace(affiliateLink))
            return Result.Invalid(PromotionErrors.InvalidAffiliateLink.ToValidationError());
        if (string.IsNullOrWhiteSpace(message))
            return Result.Invalid(PromotionErrors.InvalidMessage.ToValidationError());

        AffiliateLink = affiliateLink.Trim();
        Message = message;
        Status = PromotionStatus.Sent;
        return Result.Success();
    }

    public void Expire()
    {
        if (Status == PromotionStatus.AwaitingLink)
            Status = PromotionStatus.Expired;
    }

    public bool IsExpired(DateTimeOffset now) => ExpiresAt <= now;
}
