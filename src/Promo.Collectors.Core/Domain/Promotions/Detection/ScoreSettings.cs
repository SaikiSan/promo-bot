namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>
/// Score weights (Collection:Score):
/// score = discountPct × DiscountWeight
///       + min(savings, SavingsCap) / SavingsDivisor × SavingsWeight
///       + (lowest price in 90 days ? LowestPriceBonus : 0)
///       − (low confidence ? LowConfidencePenalty : 0)
/// </summary>
public sealed class ScoreSettings
{
    public decimal DiscountWeight { get; init; } = 0.6m;
    public decimal SavingsCap { get; init; } = 200m;
    public decimal SavingsDivisor { get; init; } = 2m;
    public decimal SavingsWeight { get; init; } = 0.3m;
    public decimal LowestPriceBonus { get; init; } = 10m;
    public decimal LowConfidencePenalty { get; init; } = 15m;
}
