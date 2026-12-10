using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Promo.Collectors.Core.Domain.Promotions.Detection;

public enum FilterResult
{
    Allowed,
    BelowMinimumPrice,
    BlockedWord
}

/// <summary>Excludes products by minimum price and blocked whole words in the name (case and accent insensitive).</summary>
public static class ProductFilter
{
    public static FilterResult Check(string productName, decimal price, FilterSettings settings)
    {
        if (settings.MinPrice > 0 && price < settings.MinPrice)
            return FilterResult.BelowMinimumPrice;

        var name = Normalize(productName);
        foreach (var word in settings.BlockedWords)
        {
            var blocked = Normalize(word).Trim();
            if (blocked.Length == 0)
                continue;

            if (Regex.IsMatch(name, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(blocked)}(?![\p{{L}}\p{{N}}])"))
                return FilterResult.BlockedWord;
        }

        return FilterResult.Allowed;
    }

    private static string Normalize(string value)
    {
        var decomposed = value.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(c);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
