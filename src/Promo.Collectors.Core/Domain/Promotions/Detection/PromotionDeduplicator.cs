namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>
/// No new promotion for the same product within DedupWindowHours of the last one,
/// unless the effective price dropped at least DedupExtraDropPct below the last promotion's final value.
/// </summary>
public static class PromotionDeduplicator
{
    public static bool IsDuplicate(Promotion? lastPromotion, decimal effectivePrice, DateTimeOffset now, DetectionSettings settings)
    {
        if (lastPromotion is null || now - lastPromotion.CreatedAt >= settings.DedupWindow)
            return false;

        var requiredPrice = lastPromotion.FinalValue * (1m - (settings.DedupExtraDropPct / 100m));
        return effectivePrice > requiredPrice;
    }
}
