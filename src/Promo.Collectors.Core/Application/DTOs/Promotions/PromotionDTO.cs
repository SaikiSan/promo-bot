namespace Promo.Collectors.Core.Application.DTOs.Promotions;

/// <summary>A promotion as listed by the API, with what is needed to generate the affiliate link by hand.</summary>
public record PromotionDTO
{
    public long Id { get; init; }
    public long ProductId { get; init; }
    public string ProductExternalId { get; init; } = "";
    public string ProductName { get; init; } = "";
    /// <summary>Open this url in the store's affiliate portal to generate the link.</summary>
    public string ProductUrl { get; init; } = "";
    public string? ProductImageUrl { get; init; }
    public string? Category { get; init; }
    public decimal OriginalValue { get; init; }
    public decimal FinalValue { get; init; }
    public decimal? PixValue { get; init; }
    public decimal DiscountPct { get; init; }
    public string[] DiscountTypes { get; init; } = [];
    public string? CouponCode { get; init; }
    public string? EventName { get; init; }
    public short? InterestFreeInstallments { get; init; }
    public string? AffiliateLink { get; init; }
    public string Message { get; init; } = "";
    public decimal Score { get; init; }
    public string Status { get; init; } = "";
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}
