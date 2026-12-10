namespace Promo.Collectors.Core.Domain.Promotions.Detection;

public enum DetectionRule
{
    /// <summary>Rule 1: effective price ≥ N% below the 30-day median.</summary>
    BelowMedian,
    /// <summary>Rule 2: effective price is the lowest of the last 90 days.</summary>
    LowestInWindow,
    /// <summary>Rule 3: not enough history, store-informed discount ≥ N% (low confidence).</summary>
    StoreDiscountWithoutHistory
}

/// <summary>Outcome of <see cref="PromotionDetector.Detect"/>.</summary>
public sealed record DetectionResult
{
    public bool IsDeal { get; init; }
    /// <summary>Rules that matched (empty when not a deal).</summary>
    public IReadOnlyList<DetectionRule> MatchedRules { get; init; } = [];
    public bool HasEnoughHistory { get; init; }

    /// <summary>Lowest effective price now (card or PIX, minus coupon).</summary>
    public decimal EffectivePrice { get; init; }
    /// <summary>Card price minus coupon (base for installments).</summary>
    public decimal CardPrice { get; init; }
    /// <summary>PIX price minus coupon, when the store has a PIX price lower than the card price.</summary>
    public decimal? PixPrice { get; init; }

    public decimal? Median { get; init; }
    public decimal? LowestInWindow { get; init; }
    /// <summary>Reference ("from") value: 30-day median, or the store's original price without history.</summary>
    public decimal? ReferencePrice { get; init; }
    public decimal DiscountPct { get; init; }
    public decimal Savings { get; init; }

    public bool IsLowestInWindow { get; init; }
    public bool IsLowConfidence { get; init; }
    public decimal Score { get; init; }
    public IReadOnlyList<DiscountType> DiscountTypes { get; init; } = [];
}
