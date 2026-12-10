namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>Everything the evaluator needs for one category.</summary>
/// <param name="Validity">How long a promotion is valid (the collection interval of the category).</param>
/// <param name="Emoji">Emoji in front of the product name in the message.</param>
public sealed record PromotionRules(
    DetectionSettings Detection,
    ScoreSettings Score,
    FilterSettings Filter,
    TimeSpan Validity,
    string Emoji = PromotionRules.DefaultEmoji)
{
    public const string DefaultEmoji = "💄";
}
