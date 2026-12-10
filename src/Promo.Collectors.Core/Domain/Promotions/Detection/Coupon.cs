namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>A coupon found for the product: a fixed amount or a percentage off.</summary>
public sealed record Coupon(string Code, decimal? Amount = null, decimal? Percent = null)
{
    /// <summary>Discount this coupon gives on <paramref name="price"/>, never leaving the price below R$ 0,01.</summary>
    public decimal DiscountFor(decimal price)
    {
        var discount = Amount ?? (Percent is { } pct ? price * pct / 100m : 0m);
        discount = Math.Round(Math.Max(discount, 0m), 2, MidpointRounding.AwayFromZero);
        return Math.Min(discount, price - 0.01m);
    }
}
