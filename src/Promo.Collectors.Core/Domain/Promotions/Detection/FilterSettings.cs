namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>Product filters (Collection:Filters, extended per category).</summary>
public sealed class FilterSettings
{
    /// <summary>Products whose card price is below this value are ignored. 0 = no minimum.</summary>
    public decimal MinPrice { get; init; }
    /// <summary>Whole words (case and accent insensitive) that exclude a product by its name, e.g. "kit", "refil".</summary>
    public IReadOnlyList<string> BlockedWords { get; init; } = [];
}
