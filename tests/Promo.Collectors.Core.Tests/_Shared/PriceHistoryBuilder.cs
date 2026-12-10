using Promo.Collectors.Core.Domain.Products;

namespace Promo.Collectors.Core.Tests._Shared;

/// <summary>
/// Builds a fictitious price history the way collectors record it: one snapshot per price change.
/// <c>PriceHistoryBuilder.At(Now).Since(60, 100m).Then(10, 80m)</c> = R$ 100 from 60 days ago, R$ 80 from 10 days ago.
/// </summary>
public sealed class PriceHistoryBuilder
{
    public const long ProductId = 1;
    public static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly DateTimeOffset _now;
    private readonly List<PriceSnapshot> _snapshots = [];

    private PriceHistoryBuilder(DateTimeOffset now) => _now = now;

    public static PriceHistoryBuilder At(DateTimeOffset now) => new(now);

    public PriceHistoryBuilder Since(double daysAgo, decimal price, decimal? pixPrice = null, decimal? originalPrice = null)
        => Then(daysAgo, price, pixPrice, originalPrice);

    public PriceHistoryBuilder Then(double daysAgo, decimal price, decimal? pixPrice = null, decimal? originalPrice = null)
    {
        _snapshots.Add(new PriceSnapshot
        {
            ProductId = ProductId,
            Price = price,
            PixPrice = pixPrice,
            OriginalPrice = originalPrice,
            CollectedAt = _now.AddDays(-daysAgo)
        });
        return this;
    }

    /// <summary>Alternates <paramref name="prices"/> every <paramref name="everyDays"/> days, starting <paramref name="fromDaysAgo"/> ago.</summary>
    public PriceHistoryBuilder Oscillating(double fromDaysAgo, double everyDays, params decimal[] prices)
    {
        var i = 0;
        for (var daysAgo = fromDaysAgo; daysAgo > 0; daysAgo -= everyDays)
            Then(daysAgo, prices[i++ % prices.Length]);
        return this;
    }

    public List<PriceSnapshot> Build() => _snapshots.OrderBy(s => s.CollectedAt).ToList();
}
