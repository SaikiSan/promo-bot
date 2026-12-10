namespace Promo.Collectors.Core.Domain.Products;

public static class PriceSnapshotErrors
{
    public static readonly Error InvalidPrice = new(
        "PriceSnapshot.InvalidPrice",
        "The price must be greater than zero");

    public static readonly Error InvalidPixPrice = new(
        "PriceSnapshot.InvalidPixPrice",
        "The PIX price must be greater than zero");

    public static readonly Error InvalidOriginalPrice = new(
        "PriceSnapshot.InvalidOriginalPrice",
        "The original price must be greater than zero");
}
