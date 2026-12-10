using Promo.Collectors.Core.Domain.Products;
using Promo.Collectors.Core.Domain.Promotions.Messages;

namespace Promo.Collectors.Core.Domain.Promotions.Detection;

public enum EvaluationOutcome
{
    Created,
    Filtered,
    NotADeal,
    Duplicate,
    Invalid
}

public sealed record PromotionEvaluation(
    EvaluationOutcome Outcome,
    Promotion? Promotion = null,
    DetectionResult? Detection = null,
    FilterResult Filter = FilterResult.Allowed,
    IReadOnlyCollection<ValidationError>? Errors = null)
{
    public bool IsCreated => Outcome == EvaluationOutcome.Created;
}

/// <summary>
/// The whole decision for one observed offer, common to every collector:
/// filters → detection → dedup → message → <see cref="Promotion"/> (status AwaitingLink, no affiliate link yet).
/// </summary>
public static class PromotionEvaluator
{
    /// <param name="product">Already persisted product (its Id is used).</param>
    /// <param name="history">See <see cref="PromotionDetector.Detect"/>.</param>
    /// <param name="lastPromotion">Most recent promotion of the product, for dedup.</param>
    public static PromotionEvaluation Evaluate(
        Product product,
        ObservedOffer offer,
        IEnumerable<PriceSnapshot> history,
        Promotion? lastPromotion,
        PromotionRules rules)
    {
        var filter = ProductFilter.Check(product.Name, offer.Price, rules.Filter);
        if (filter != FilterResult.Allowed)
            return new PromotionEvaluation(EvaluationOutcome.Filtered, Filter: filter);

        var detection = PromotionDetector.Detect(offer, history, rules.Detection, rules.Score);
        if (!detection.IsDeal || detection.ReferencePrice is not { } reference)
            return new PromotionEvaluation(EvaluationOutcome.NotADeal, Detection: detection);

        if (PromotionDeduplicator.IsDuplicate(lastPromotion, detection.EffectivePrice, offer.CollectedAt, rules.Detection))
            return new PromotionEvaluation(EvaluationOutcome.Duplicate, Detection: detection);

        var message = PromotionMessageFormatter.Format(new PromotionMessage(
            product.Name,
            reference,
            detection.EffectivePrice,
            detection.CardPrice,
            detection.PixPrice,
            detection.DiscountTypes,
            offer.Coupon?.Code,
            offer.EventName,
            offer.InterestFreeInstallments,
            detection.IsLowestInWindow,
            rules.Emoji));

        var promotion = Promotion.Create(
            product.Id,
            reference,
            detection.EffectivePrice,
            detection.PixPrice,
            detection.DiscountTypes,
            offer.Coupon?.Code,
            offer.EventName,
            offer.InterestFreeInstallments,
            message,
            detection.Score,
            offer.CollectedAt,
            offer.CollectedAt + rules.Validity);

        return promotion.IsSuccess
            ? new PromotionEvaluation(EvaluationOutcome.Created, promotion.Value, detection)
            : new PromotionEvaluation(EvaluationOutcome.Invalid, Detection: detection, Errors: promotion.ValidationErrors.ToList());
    }
}
