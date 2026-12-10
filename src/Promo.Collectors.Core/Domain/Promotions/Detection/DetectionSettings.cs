namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>Thresholds of the deal detection rules. Bound from configuration (Collection:Detection).</summary>
public sealed class DetectionSettings
{
    /// <summary>Rule 1: effective price at least this % below the 30-day median.</summary>
    public decimal MinDiscountBelowMedianPct { get; init; } = 15m;
    /// <summary>
    /// Rule 2 only counts when the lowest-in-window price is also at least this % below the 30-day median,
    /// so tiny drops (e.g. 1%) are not deals. 0 = any price below the window minimum.
    /// </summary>
    public decimal MinDiscountPctForLowestRule { get; init; } = 5m;
    /// <summary>Rule 3: store-informed discount (vs. "from" price) required when there is not enough history.</summary>
    public decimal MinStoreDiscountPctWithoutHistory { get; init; } = 30m;
    /// <summary>Minimum days of history for rules 1 and 2; below it, rule 3 (low confidence) applies.</summary>
    public int MinHistoryDays { get; init; } = 7;
    public int MedianWindowDays { get; init; } = 30;
    public int LowestPriceWindowDays { get; init; } = 90;
    /// <summary>No new promotion for the same product within this window...</summary>
    public int DedupWindowHours { get; init; } = 24;
    /// <summary>...unless the effective price drops at least this % below the last promotion's final value.</summary>
    public decimal DedupExtraDropPct { get; init; } = 5m;

    public TimeSpan MinHistory => TimeSpan.FromDays(MinHistoryDays);
    public TimeSpan MedianWindow => TimeSpan.FromDays(MedianWindowDays);
    public TimeSpan LowestPriceWindow => TimeSpan.FromDays(LowestPriceWindowDays);
    public TimeSpan DedupWindow => TimeSpan.FromHours(DedupWindowHours);
}
