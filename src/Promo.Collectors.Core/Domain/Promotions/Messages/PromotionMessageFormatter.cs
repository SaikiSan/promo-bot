using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Promo.Collectors.Core.Domain.Promotions.Messages;

/// <summary>
/// Builds the WhatsApp message of a promotion. Optional lines only appear when the data exists:
/// <code>
/// 💄 {product name, max. 80 chars}
///
/// ~{original}~ ➜ *{final}* (-{pct}%)
/// 💸 *{pix} no PIX*                     (Pix / CashPayment: "à vista")
/// 💳 ou {n}x de {installment} sem juros
/// 🎟️ Cupom: {code}
/// 🔥 {event}
/// 📉 Menor preço dos últimos 90 dias
///
/// 🛒 {affiliate link}
/// </code>
/// Money is formatted as R$ 1.234,56 regardless of the server culture.
/// </summary>
public static partial class PromotionMessageFormatter
{
    public const int ProductNameMaxLength = 80;
    public const string LinkPrefix = "🛒 ";
    public const string LowestPriceLine = "📉 Menor preço dos últimos 90 dias";

    private static readonly NumberFormatInfo BrazilianNumberFormat = new()
    {
        NumberDecimalSeparator = ",",
        NumberGroupSeparator = ".",
        NumberGroupSizes = [3]
    };

    public static string Format(PromotionMessage message, string? affiliateLink = null)
    {
        var lines = new List<string>
        {
            $"{message.Emoji} {FormatProductName(message.ProductName)}",
            string.Empty,
            $"~{Money(message.OriginalValue)}~ ➜ *{Money(message.FinalValue)}* (-{Percent(message.FinalValue, message.OriginalValue)}%)"
        };

        var types = message.DiscountTypes;

        if (message.PixValue is { } pix && (types.Contains(DiscountType.Pix) || types.Contains(DiscountType.CashPayment)))
            lines.Add($"💸 *{Money(pix)} {(types.Contains(DiscountType.Pix) ? "no PIX" : "à vista")}*");

        if (message.InterestFreeInstallments is { } n and > 1)
            lines.Add($"💳 ou {n}x de {Money(RoundMoney(message.CardPrice / n))} sem juros");

        if (types.Contains(DiscountType.Coupon) && !string.IsNullOrWhiteSpace(message.CouponCode))
            lines.Add($"🎟️ Cupom: {message.CouponCode.Trim()}");

        if (types.Contains(DiscountType.SeasonalEvent) && !string.IsNullOrWhiteSpace(message.EventName))
            lines.Add($"🔥 {message.EventName.Trim()}");

        if (message.IsLowestInWindow)
            lines.Add(LowestPriceLine);

        var text = string.Join('\n', lines);
        return string.IsNullOrWhiteSpace(affiliateLink) ? text : AppendAffiliateLink(text, affiliateLink);
    }

    /// <summary>
    /// Regenerates a message created without link (or with another link) with <paramref name="affiliateLink"/>.
    /// Equivalent to calling <see cref="Format"/> with the link.
    /// </summary>
    public static string AppendAffiliateLink(string message, string affiliateLink)
    {
        var withoutLink = LinkBlockRegex().Replace(message, string.Empty).TrimEnd();
        return $"{withoutLink}\n\n{LinkPrefix}{affiliateLink.Trim()}";
    }

    public static string Money(decimal value)
        => "R$ " + RoundMoney(value).ToString("#,##0.00", BrazilianNumberFormat);

    /// <summary>Discount shown as a whole number (the stored value has 2 decimals).</summary>
    public static string Percent(decimal finalValue, decimal originalValue)
    {
        var pct = originalValue <= 0 ? 0 : 100m * (1m - (finalValue / originalValue));
        return Math.Round(pct, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
    }

    /// <summary>Removes WhatsApp formatting characters, collapses spaces and cuts at a word boundary (max. 80 chars).</summary>
    public static string FormatProductName(string name)
    {
        var clean = WhitespaceRegex().Replace(FormattingCharsRegex().Replace(name, string.Empty), " ").Trim();
        if (clean.Length <= ProductNameMaxLength)
            return clean;

        var cut = clean[..(ProductNameMaxLength - 1)];
        var lastSpace = cut.LastIndexOf(' ');
        if (lastSpace >= ProductNameMaxLength / 2)
            cut = cut[..lastSpace];

        return new StringBuilder(cut.TrimEnd(' ', ',', '-', '.', ';', ':')).Append('…').ToString();
    }

    private static decimal RoundMoney(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    [GeneratedRegex(@"\n*🛒 [^\n]*\s*$")]
    private static partial Regex LinkBlockRegex();

    [GeneratedRegex(@"[*_~`]")]
    private static partial Regex FormattingCharsRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}
