using Promo.Collectors.Core.Domain.Promotions.Detection;

namespace Promo.Collectors.Core.Application.Common.Interfaces;

/// <summary>Access to one store. Each collector implements it; everything else is shared.</summary>
public interface IStoreClient
{
    /// <summary>Store name used in events and candidates (e.g. "mercadolivre").</summary>
    string StoreName { get; }

    Task<Result<IReadOnlyList<StoreListing>>> SearchAsync(string term, CancellationToken cancellationToken);
}

/// <summary>A product as found in the store, with the prices read in this collection.</summary>
public sealed record StoreListing(
    string ExternalId,
    string Title,
    string Url,
    string? ImageUrl,
    decimal Price,
    decimal? PixPrice = null,
    decimal? OriginalPrice = null,
    Coupon? Coupon = null,
    string? EventName = null,
    short? InterestFreeInstallments = null,
    IReadOnlyCollection<DiscountType>? StoreDiscountTypes = null)
{
    public ObservedOffer ToObservedOffer(DateTimeOffset collectedAt)
        => new(Price, PixPrice, OriginalPrice, collectedAt, Coupon, EventName, InterestFreeInstallments, StoreDiscountTypes);
}
