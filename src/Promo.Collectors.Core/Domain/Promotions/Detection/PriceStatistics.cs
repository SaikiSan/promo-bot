using Promo.Collectors.Core.Domain.Products;

namespace Promo.Collectors.Core.Domain.Promotions.Detection;

/// <summary>
/// Statistics over a price history where a snapshot is only recorded when the price changes.
/// Each snapshot's price is in effect from its CollectedAt until the next snapshot (or "now"),
/// so the median is weighted by how long each price lasted, not by the number of snapshots.
/// </summary>
public static class PriceStatistics
{
    public readonly record struct PriceSegment(decimal Price, TimeSpan Duration);

    /// <summary>Lowest of card and PIX price.</summary>
    public static decimal EffectivePrice(PriceSnapshot snapshot)
        => snapshot.PixPrice is { } pix && pix < snapshot.Price ? pix : snapshot.Price;

    /// <summary>
    /// Price segments inside [now - window, now). <paramref name="ordered"/> must be sorted by CollectedAt and
    /// should include the last snapshot before the window start (it is the price in effect when the window opens).
    /// </summary>
    public static List<PriceSegment> Segments(IReadOnlyList<PriceSnapshot> ordered, DateTimeOffset now, TimeSpan window)
    {
        var windowStart = now - window;
        var segments = new List<PriceSegment>(ordered.Count);

        for (var i = 0; i < ordered.Count; i++)
        {
            var start = Max(ordered[i].CollectedAt, windowStart);
            var end = i + 1 < ordered.Count ? Min(ordered[i + 1].CollectedAt, now) : now;

            if (end > start)
                segments.Add(new PriceSegment(EffectivePrice(ordered[i]), end - start));
        }

        return segments;
    }

    /// <summary>Time-weighted median; when the cumulative weight hits exactly half, averages the two prices.</summary>
    public static decimal? WeightedMedian(IReadOnlyCollection<PriceSegment> segments)
    {
        if (segments.Count == 0)
            return null;

        var sorted = segments.OrderBy(s => s.Price).ToList();
        var total = sorted.Sum(s => s.Duration.Ticks);
        var half = total / 2m;
        decimal cumulative = 0;

        for (var i = 0; i < sorted.Count; i++)
        {
            cumulative += sorted[i].Duration.Ticks;
            if (cumulative > half)
                return sorted[i].Price;
            if (cumulative == half)
                return i + 1 < sorted.Count ? (sorted[i].Price + sorted[i + 1].Price) / 2m : sorted[i].Price;
        }

        return sorted[^1].Price;
    }

    public static decimal? Minimum(IReadOnlyCollection<PriceSegment> segments)
        => segments.Count == 0 ? null : segments.Min(s => s.Price);

    /// <summary>% that <paramref name="price"/> is below <paramref name="reference"/>, rounded to 2 decimals (same formula as the DB column).</summary>
    public static decimal DiscountPct(decimal price, decimal reference)
        => reference <= 0 ? 0 : Math.Round(100m * (1m - (price / reference)), 2, MidpointRounding.AwayFromZero);

    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;
    private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
}
