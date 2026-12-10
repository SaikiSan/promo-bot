namespace Promo.Collectors.Core.Domain.Promotions.Messages;

/// <summary>Data shown in the WhatsApp message of a promotion.</summary>
/// <param name="CardPrice">Card price (minus coupon); base for the installment value.</param>
public sealed record PromotionMessage(
    string ProductName,
    decimal OriginalValue,
    decimal FinalValue,
    decimal CardPrice,
    decimal? PixValue,
    IReadOnlyCollection<DiscountType> DiscountTypes,
    string? CouponCode,
    string? EventName,
    short? InterestFreeInstallments,
    bool IsLowestInWindow,
    string Emoji = "💄");
