namespace Promo.Collectors.Core.Domain.Promotions;

/// <summary>
/// Kinds of discount a promotion can combine (stored as a Postgres enum array: discount_type[]).
/// Database labels are the snake_case names (price_reduced, coupon, ...).
/// </summary>
public enum DiscountType
{
    /// <summary>Regular price drop.</summary>
    PriceReduced,
    Coupon,
    Pix,
    /// <summary>Boleto / debit.</summary>
    CashPayment,
    FlashSale,
    DealOfTheDay,
    /// <summary>11.11, Black Friday, Mother's Day...</summary>
    SeasonalEvent,
    BuyMoreSaveMore,
    Cashback,
    FirstPurchase
}
