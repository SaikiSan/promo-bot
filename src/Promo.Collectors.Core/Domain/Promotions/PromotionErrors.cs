namespace Promo.Collectors.Core.Domain.Promotions;

public static class PromotionErrors
{
    public static readonly Error NotFound = new(
        "Promotion.NotFound",
        "The promotion with the specified identifier was not found");

    public static readonly Error InvalidOriginalValue = new(
        "Promotion.InvalidOriginalValue",
        "The original value must be greater than zero");

    public static readonly Error InvalidFinalValue = new(
        "Promotion.InvalidFinalValue",
        "The final value must be greater than zero");

    public static readonly Error InvalidPixValue = new(
        "Promotion.InvalidPixValue",
        "The PIX value must be greater than zero");

    public static readonly Error MissingDiscountType = new(
        "Promotion.MissingDiscountType",
        "A promotion must have at least one discount type");

    public static readonly Error InvalidCouponCode = new(
        "Promotion.InvalidCouponCode",
        $"The coupon code must have at most {Promotion.CouponCodeMaxLength} characters");

    public static readonly Error InvalidEventName = new(
        "Promotion.InvalidEventName",
        $"The event name must have at most {Promotion.EventNameMaxLength} characters");

    public static readonly Error InvalidInstallments = new(
        "Promotion.InvalidInstallments",
        "The number of interest-free installments must be greater than zero");

    public static readonly Error InvalidMessage = new(
        "Promotion.InvalidMessage",
        "The promotion message cannot be empty");

    public static readonly Error InvalidExpiration = new(
        "Promotion.InvalidExpiration",
        "The expiration must be after the creation date");

    public static readonly Error InvalidAffiliateLink = new(
        "Promotion.InvalidAffiliateLink",
        "The affiliate link cannot be empty");

    public static readonly Error Expired = new(
        "Promotion.Expired",
        "The promotion has expired; the next collection creates a new one if the price is still good");

    public static readonly Error NotAwaitingLink = new(
        "Promotion.NotAwaitingLink",
        "Only promotions awaiting an affiliate link can receive one");
}
