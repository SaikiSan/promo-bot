using Promo.Collectors.Core.Domain.Promotions.Detection;

namespace Promo.Collectors.Core.Application.Configurations;

/// <summary>
/// Collection settings (section "Collection"). Adding a category is configuration only:
/// a new entry in <see cref="Categories"/> with its search terms and optional overrides.
/// </summary>
public sealed class CollectionOptions
{
    public const string SectionName = "Collection";

    /// <summary>Turns the periodic collection job on/off (manual runs through the API still work).</summary>
    public bool Enabled { get; init; } = true;
    /// <summary>Wait after startup before the first run.</summary>
    public int StartupDelaySeconds { get; init; } = 15;
    /// <summary>Default collection interval (also the promotion validity). Overridable per category.</summary>
    public int IntervalMinutes { get; init; } = 120;
    public string DefaultEmoji { get; init; } = PromotionRules.DefaultEmoji;
    public DetectionSettings Detection { get; init; } = new();
    public ScoreSettings Score { get; init; } = new();
    public FilterSettings Filters { get; init; } = new();
    public List<CategoryOptions> Categories { get; init; } = [];

    public TimeSpan IntervalFor(CategoryOptions category)
        => TimeSpan.FromMinutes(category.IntervalMinutes ?? IntervalMinutes);

    /// <summary>Global rules with the category overrides (interval, emoji, minimum price, extra blocked words).</summary>
    public PromotionRules RulesFor(CategoryOptions category)
    {
        var filter = new FilterSettings
        {
            MinPrice = category.MinPrice ?? Filters.MinPrice,
            BlockedWords = Filters.BlockedWords
                .Concat(category.BlockedWords)
                .Where(w => !string.IsNullOrWhiteSpace(w))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList()
        };

        return new PromotionRules(
            Detection,
            Score,
            filter,
            IntervalFor(category),
            string.IsNullOrWhiteSpace(category.Emoji) ? DefaultEmoji : category.Emoji);
    }
}

public sealed class CategoryOptions
{
    /// <summary>Category name stored in products.category (e.g. "bases").</summary>
    public string Name { get; init; } = "";
    public List<string> SearchTerms { get; init; } = [];
    public bool Enabled { get; init; } = true;
    public int? IntervalMinutes { get; init; }
    public string? Emoji { get; init; }
    public decimal? MinPrice { get; init; }
    /// <summary>Added to the global blocked words.</summary>
    public List<string> BlockedWords { get; init; } = [];
}
