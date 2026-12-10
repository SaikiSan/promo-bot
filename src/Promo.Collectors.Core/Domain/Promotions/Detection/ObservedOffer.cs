namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>What a collector read from the store for a product in one collection.</summary>
/// <param name="Price">Card price.</param>
/// <param name="PixPrice">PIX / upfront price, when the store shows one.</param>
/// <param name="OriginalPrice">The "from" price displayed by the store.</param>
/// <param name="StoreDiscountTypes">
/// Discount kinds identified by the collector from store data (flash sale, deal of the day, cashback...).
/// Price-derived kinds (PriceReduced, Pix, Coupon, SeasonalEvent) are added by the detector.
/// </param>
public sealed record ObservedOffer(
    decimal Price,
    decimal? PixPrice,
    decimal? OriginalPrice,
    DateTimeOffset CollectedAt,
    Coupon? Coupon = null,
    string? EventName = null,
    short? InterestFreeInstallments = null,
    IReadOnlyCollection<DiscountType>? StoreDiscountTypes = null);
