namespace Promo.Collectors.Core.Domain.Promotions.Detection;

public static class PromotionScore
{
    public static decimal Calculate(
        decimal discountPct,
        decimal savings,
        bool isLowestInWindow,
        bool isLowConfidence,
        ScoreSettings settings)
    {
        var score = (discountPct * settings.DiscountWeight)
                    + (Math.Min(Math.Max(savings, 0m), settings.SavingsCap) / settings.SavingsDivisor * settings.SavingsWeight)
                    + (isLowestInWindow ? settings.LowestPriceBonus : 0m)
                    - (isLowConfidence ? settings.LowConfidencePenalty : 0m);

        return Math.Round(score, 2, MidpointRounding.AwayFromZero);
    }
}
