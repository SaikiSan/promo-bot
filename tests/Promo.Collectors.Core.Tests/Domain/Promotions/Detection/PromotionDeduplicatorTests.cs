namespace Promo.Collectors.Core.Tests.Domain.Promotions.Detection;

[TestFixture]
public class PromotionDeduplicatorTests
{
    private static readonly DateTimeOffset Now = PriceHistoryBuilder.Now;
    private static readonly DetectionSettings Settings = new();

    private static Promotion LastPromotion(double hoursAgo, decimal finalValue)
        => Promotion.Create(1, 100m, finalValue, null, [DiscountType.PriceReduced], null, null, null, "m", 10m,
            Now.AddHours(-hoursAgo), Now.AddHours(-hoursAgo + 2)).Value;

    [Test]
    public void WithoutPreviousPromotion_ShouldNotBeDuplicate()
    {
        PromotionDeduplicator.IsDuplicate(null, 80m, Now, Settings).Should().BeFalse();
    }

    [TestCase(80, true)]     // same price
    [TestCase(78, true)]     // 2.5% lower
    [TestCase(76.01, true)]  // just under 5%
    [TestCase(76, false)]    // exactly 5% lower
    [TestCase(75, false)]    // 6.25% lower
    public void WithinWindow_ShouldOnlyAllowAnExtraDropOf5Pct(decimal price, bool duplicate)
    {
        PromotionDeduplicator.IsDuplicate(LastPromotion(10, 80m), price, Now, Settings).Should().Be(duplicate);
    }

    [TestCase(24)]
    [TestCase(30)]
    public void AfterWindow_ShouldNotBeDuplicate(double hoursAgo)
    {
        PromotionDeduplicator.IsDuplicate(LastPromotion(hoursAgo, 80m), 80m, Now, Settings).Should().BeFalse();
    }

    [Test]
    public void Window_ShouldComeFromSettings()
    {
        var settings = new DetectionSettings { DedupWindowHours = 48, DedupExtraDropPct = 10m };

        PromotionDeduplicator.IsDuplicate(LastPromotion(30, 80m), 75m, Now, settings).Should().BeTrue();
        PromotionDeduplicator.IsDuplicate(LastPromotion(30, 80m), 72m, Now, settings).Should().BeFalse();
    }
}
