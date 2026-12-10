namespace Promo.Collectors.Core.Domain.Products;

/// <summary>
/// One entry of a product's price history. Only recorded when the price changes
/// compared to the product's last snapshot. Keyed by (ProductId, CollectedAt).
/// </summary>
public class PriceSnapshot
{
    public long ProductId { get; set; }
    /// <summary>Credit card price.</summary>
    public decimal Price { get; set; }
    /// <summary>PIX / upfront price, when different from <see cref="Price"/>.</summary>
    public decimal? PixPrice { get; set; }
    /// <summary>The "from" price displayed by the store.</summary>
    public decimal? OriginalPrice { get; set; }
    public DateTimeOffset CollectedAt { get; set; }

    public static Result<PriceSnapshot> Create(
        long productId,
        decimal price,
        decimal? pixPrice,
        decimal? originalPrice,
        DateTimeOffset collectedAt)
    {
        var errors = new List<ValidationError>();

        if (price <= 0)
            errors.Add(PriceSnapshotErrors.InvalidPrice.ToValidationError());
        if (pixPrice is <= 0)
            errors.Add(PriceSnapshotErrors.InvalidPixPrice.ToValidationError());
        if (originalPrice is <= 0)
            errors.Add(PriceSnapshotErrors.InvalidOriginalPrice.ToValidationError());

        if (errors.Count != 0)
            return Result.Invalid(errors);

        return Result.Success(new PriceSnapshot
        {
            ProductId = productId,
            Price = price,
            PixPrice = pixPrice == price ? null : pixPrice,
            OriginalPrice = originalPrice,
            CollectedAt = collectedAt
        });
    }

    /// <summary>True when the prices differ from <paramref name="other"/> (used to skip unchanged snapshots).</summary>
    public bool HasDifferentPricesThan(PriceSnapshot? other)
        => other is null
           || other.Price != Price
           || other.PixPrice != PixPrice
           || other.OriginalPrice != OriginalPrice;
}
