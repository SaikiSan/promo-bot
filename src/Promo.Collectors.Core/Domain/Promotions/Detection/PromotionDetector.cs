using Promo.Collectors.Core.Domain.Products;

namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>
/// Decides whether an observed offer is a real deal, based on the product's own price history.
/// Effective price = lowest of card and PIX price, minus the coupon when there is one.
/// It is a deal when ANY of:
///   1. effective price ≥ MinDiscountBelowMedianPct below the time-weighted median of the last MedianWindowDays;
///   2. effective price is strictly lower than every price of the last LowestPriceWindowDays
///      and at least MinDiscountPctForLowestRule below the median;
///   3. less than MinHistoryDays of history and the store's "from" price shows ≥ MinStoreDiscountPctWithoutHistory
///      (low confidence, reduced score).
/// Rules 1 and 2 only apply with enough history; without it only rule 3 applies.
/// </summary>
public static class PromotionDetector
{
    /// <param name="history">
    /// Product snapshots, ideally the last <see cref="DetectionSettings.LowestPriceWindowDays"/> days plus the last
    /// snapshot before that. Snapshots at or after <see cref="ObservedOffer.CollectedAt"/> are ignored, so it is safe
    /// to record the current snapshot before detecting.
    /// </param>
    public static DetectionResult Detect(
        ObservedOffer offer,
        IEnumerable<PriceSnapshot> history,
        DetectionSettings detection,
        ScoreSettings score)
    {
        var now = offer.CollectedAt;
        var ordered = history
            .Where(h => h.CollectedAt < now)
            .OrderBy(h => h.CollectedAt)
            .ToList();

        var cardPrice = ApplyCoupon(offer.Price, offer.Coupon);
        decimal? pixPrice = offer.PixPrice is { } pix && pix < offer.Price ? ApplyCoupon(pix, offer.Coupon) : null;
        var effective = Math.Min(cardPrice, pixPrice ?? cardPrice);

        var hasEnoughHistory = ordered.Count > 0 && now - ordered[0].CollectedAt >= detection.MinHistory;

        var result = new DetectionResult
        {
            EffectivePrice = effective,
            CardPrice = cardPrice,
            PixPrice = pixPrice,
            HasEnoughHistory = hasEnoughHistory
        };

        return hasEnoughHistory
            ? DetectWithHistory(result, offer, ordered, detection, score)
            : DetectWithoutHistory(result, offer, detection, score);
    }

    private static DetectionResult DetectWithHistory(
        DetectionResult result,
        ObservedOffer offer,
        List<PriceSnapshot> ordered,
        DetectionSettings detection,
        ScoreSettings score)
    {
        var now = offer.CollectedAt;
        var median = PriceStatistics.WeightedMedian(PriceStatistics.Segments(ordered, now, detection.MedianWindow));
        var lowest = PriceStatistics.Minimum(PriceStatistics.Segments(ordered, now, detection.LowestPriceWindow));

        var rules = new List<DetectionRule>();
        var belowMedianPct = median is { } m ? PriceStatistics.DiscountPct(result.EffectivePrice, m) : 0m;
        if (median is not null && belowMedianPct >= detection.MinDiscountBelowMedianPct)
            rules.Add(DetectionRule.BelowMedian);

        // IsLowestInWindow is a fact (message line and score bonus); the rule also needs a minimum discount.
        var isLowest = lowest is { } low && result.EffectivePrice < low;
        if (isLowest && median is not null && belowMedianPct >= detection.MinDiscountPctForLowestRule)
            rules.Add(DetectionRule.LowestInWindow);

        result = result with { Median = median, LowestInWindow = lowest, IsLowestInWindow = isLowest };

        // The median is always ≥ the window minimum, so a matched rule implies a positive discount on it.
        if (rules.Count == 0 || median is not { } reference || reference <= result.EffectivePrice)
            return result;

        return Complete(result, offer, rules, reference, isLowConfidence: false, score);
    }

    private static DetectionResult DetectWithoutHistory(
        DetectionResult result,
        ObservedOffer offer,
        DetectionSettings detection,
        ScoreSettings score)
    {
        if (offer.OriginalPrice is not { } original || original <= result.EffectivePrice)
            return result;

        if (PriceStatistics.DiscountPct(result.EffectivePrice, original) < detection.MinStoreDiscountPctWithoutHistory)
            return result;

        return Complete(result, offer, [DetectionRule.StoreDiscountWithoutHistory], original, isLowConfidence: true, score);
    }

    private static DetectionResult Complete(
        DetectionResult result,
        ObservedOffer offer,
        List<DetectionRule> rules,
        decimal reference,
        bool isLowConfidence,
        ScoreSettings score)
    {
        var discountPct = PriceStatistics.DiscountPct(result.EffectivePrice, reference);
        var savings = reference - result.EffectivePrice;

        return result with
        {
            IsDeal = true,
            MatchedRules = rules,
            ReferencePrice = reference,
            DiscountPct = discountPct,
            Savings = savings,
            IsLowConfidence = isLowConfidence,
            Score = PromotionScore.Calculate(discountPct, savings, result.IsLowestInWindow, isLowConfidence, score),
            DiscountTypes = ResolveDiscountTypes(offer, result, reference)
        };
    }

    private static List<DiscountType> ResolveDiscountTypes(ObservedOffer offer, DetectionResult result, decimal reference)
    {
        var types = new List<DiscountType>();

        if (offer.Price < reference)
            types.Add(DiscountType.PriceReduced);

        var storeTypes = offer.StoreDiscountTypes ?? [];
        if (result.PixPrice is not null)
            types.Add(storeTypes.Contains(DiscountType.CashPayment) ? DiscountType.CashPayment : DiscountType.Pix);

        if (offer.Coupon is not null)
            types.Add(DiscountType.Coupon);

        if (!string.IsNullOrWhiteSpace(offer.EventName))
            types.Add(DiscountType.SeasonalEvent);

        types.AddRange(storeTypes);

        var distinct = types.Distinct().ToList();
        return distinct.Count == 0 ? [DiscountType.PriceReduced] : distinct;
    }

    private static decimal ApplyCoupon(decimal price, Coupon? coupon)
        => coupon is null ? price : price - coupon.DiscountFor(price);
}
