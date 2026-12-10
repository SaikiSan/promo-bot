namespace Promo.Collectors.Core.Tests.Domain.Promotions.Detection;

[TestFixture]
public class PriceStatisticsTests
{
    private static readonly DateTimeOffset Now = PriceHistoryBuilder.Now;
    private static readonly TimeSpan ThirtyDays = TimeSpan.FromDays(30);

    [Test]
    public void WeightedMedian_ShouldWeightPricesByHowLongTheyLasted()
    {
        // 25 days at R$ 100, 5 days at R$ 50: a plain median of the 2 snapshots would be R$ 75.
        var history = PriceHistoryBuilder.At(Now).Since(40, 100m).Then(5, 50m).Build();

        var median = PriceStatistics.WeightedMedian(PriceStatistics.Segments(history, Now, ThirtyDays));

        median.Should().Be(100m);
    }

    [Test]
    public void WeightedMedian_WhenHalfTheTimeAtEachPrice_ShouldAverageThem()
    {
        var history = PriceHistoryBuilder.At(Now).Since(30, 100m).Then(15, 80m).Build();

        PriceStatistics.WeightedMedian(PriceStatistics.Segments(history, Now, ThirtyDays)).Should().Be(90m);
    }

    [Test]
    public void WeightedMedian_WithoutSegments_ShouldBeNull()
    {
        PriceStatistics.WeightedMedian([]).Should().BeNull();
    }

    [Test]
    public void Segments_ShouldClipTheSnapshotBeforeTheWindowToTheWindowStart()
    {
        var history = PriceHistoryBuilder.At(Now).Since(100, 100m).Then(10, 90m).Build();

        var segments = PriceStatistics.Segments(history, Now, ThirtyDays);

        segments.Should().Equal(
            new PriceStatistics.PriceSegment(100m, TimeSpan.FromDays(20)),
            new PriceStatistics.PriceSegment(90m, TimeSpan.FromDays(10)));
    }

    [Test]
    public void Minimum_ShouldIgnorePricesSupersededBeforeTheWindow()
    {
        var history = PriceHistoryBuilder.At(Now).Since(100, 50m).Then(40, 100m).Then(10, 90m).Build();

        PriceStatistics.Minimum(PriceStatistics.Segments(history, Now, ThirtyDays)).Should().Be(90m);
    }

    [Test]
    public void EffectivePrice_ShouldBeTheLowestOfCardAndPix()
    {
        PriceStatistics.EffectivePrice(new() { Price = 100m, PixPrice = 90m }).Should().Be(90m);
        PriceStatistics.EffectivePrice(new() { Price = 100m, PixPrice = null }).Should().Be(100m);
    }

    [TestCase(80, 100, 20)]
    [TestCase(79.90, 100, 20.10)]
    [TestCase(66.66, 99.99, 33.33)]
    [TestCase(100, 100, 0)]
    public void DiscountPct_ShouldMatchTheDatabaseFormula(decimal price, decimal reference, decimal expected)
    {
        PriceStatistics.DiscountPct(price, reference).Should().Be(expected);
    }
}
