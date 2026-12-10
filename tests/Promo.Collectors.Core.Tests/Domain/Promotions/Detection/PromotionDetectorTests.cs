namespace Promo.Collectors.Core.Tests.Domain.Promotions.Detection;

[TestFixture]
public class PromotionDetectorTests
{
    private static readonly DateTimeOffset Now = PriceHistoryBuilder.Now;
    private static readonly DetectionSettings Detection = new();
    private static readonly ScoreSettings Score = new();

    private static ObservedOffer Offer(decimal price, decimal? pix = null, decimal? original = null, Coupon? coupon = null,
        string? eventName = null, IReadOnlyCollection<DiscountType>? storeTypes = null)
        => new(price, pix, original, Now, coupon, eventName, null, storeTypes);

    private static DetectionResult Detect(ObservedOffer offer, PriceHistoryBuilder history, DetectionSettings? detection = null)
        => PromotionDetector.Detect(offer, history.Build(), detection ?? Detection, Score);

    // ---- Real drop -----------------------------------------------------------------------------------------

    [Test]
    public void RealDrop_ShouldBeDealBelowMedianAndLowestIn90Days()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m);

        var result = Detect(Offer(80m), history);

        result.IsDeal.Should().BeTrue();
        result.HasEnoughHistory.Should().BeTrue();
        result.MatchedRules.Should().Equal(DetectionRule.BelowMedian, DetectionRule.LowestInWindow);
        result.ReferencePrice.Should().Be(100m);
        result.EffectivePrice.Should().Be(80m);
        result.DiscountPct.Should().Be(20m);
        result.Savings.Should().Be(20m);
        result.IsLowestInWindow.Should().BeTrue();
        result.IsLowConfidence.Should().BeFalse();
        result.Score.Should().Be(25m); // 20×0.6 + 20/2×0.3 + 10
        result.DiscountTypes.Should().Equal(DiscountType.PriceReduced);
    }

    [Test]
    public void RealDrop_WhenCurrentSnapshotWasAlreadyRecorded_ShouldIgnoreIt()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m).Then(0, 80m);

        var result = Detect(Offer(80m), history);

        result.IsDeal.Should().BeTrue();
        result.ReferencePrice.Should().Be(100m);
    }

    [Test]
    public void PriceThatDroppedDaysAgo_ShouldStillBeDealWhileBelowMedian_ButNotLowest()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m).Then(3, 80m);

        var result = Detect(Offer(80m), history);

        result.IsDeal.Should().BeTrue();
        result.MatchedRules.Should().Equal(DetectionRule.BelowMedian);
        result.IsLowestInWindow.Should().BeFalse();
        result.Score.Should().Be(15m);
    }

    // ---- Inflated "from/to" ("de/por") -------------------------------------------------------------------------

    [Test]
    public void InflatedFromPrice_WithHistory_ShouldNotBeDeal()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m, originalPrice: 200m);

        var result = Detect(Offer(100m, original: 200m), history);

        result.IsDeal.Should().BeFalse();
        result.Median.Should().Be(100m);
    }

    [Test]
    public void InflatedFromPrice_WhenPriceWasRaisedBeforeTheSale_ShouldNotBeDeal()
    {
        // R$ 100 for months, raised to R$ 130 two weeks ago, "sale" back to R$ 99 "from R$ 199".
        var history = PriceHistoryBuilder.At(Now).Since(80, 100m).Then(14, 130m);

        var result = Detect(Offer(99m, original: 199m), history);

        result.Median.Should().Be(100m, "the reference is the median, never the store's inflated price");
        result.IsLowestInWindow.Should().BeTrue();
        result.IsDeal.Should().BeFalse("1% below the median is under the minimum discount of the lowest-price rule");
    }

    // ---- Normal oscillation ----------------------------------------------------------------------------------

    [Test]
    public void NormalOscillation_ShouldNotBeDeal()
    {
        var history = PriceHistoryBuilder.At(Now).Oscillating(60, 3, 100m, 95m, 105m, 98m);

        var result = Detect(Offer(96m), history);

        result.IsDeal.Should().BeFalse();
        result.LowestInWindow.Should().Be(95m);
    }

    [Test]
    public void PriceEqualToTheLowestOfTheWindow_ShouldNotBeLowest()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m).Then(20, 92m).Then(18, 100m);

        var result = Detect(Offer(92m), history);

        result.IsLowestInWindow.Should().BeFalse();
        result.IsDeal.Should().BeFalse();
    }

    [Test]
    public void SmallDropBelowTheLowestOf90Days_ShouldBeDealByLowestRuleOnly()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m);

        var result = Detect(Offer(92m), history);

        result.IsDeal.Should().BeTrue();
        result.MatchedRules.Should().Equal(DetectionRule.LowestInWindow);
        result.DiscountPct.Should().Be(8m);
        result.Score.Should().Be(16m); // 8×0.6 + 8/2×0.3 + 10
    }

    [TestCase(0, true)]
    [TestCase(5, false)]
    public void LowestRule_ShouldRequireTheConfiguredMinimumDiscount(decimal minPct, bool isDeal)
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m);

        var result = Detect(Offer(97m), history, new DetectionSettings { MinDiscountPctForLowestRule = minPct });

        result.IsLowestInWindow.Should().BeTrue();
        result.IsDeal.Should().Be(isDeal);
    }

    [Test]
    public void LowestRule_ShouldOnlyLookAtTheConfiguredWindow()
    {
        // R$ 70 four months ago is outside the 90-day window.
        var history = PriceHistoryBuilder.At(Now).Since(150, 100m).Then(120, 70m).Then(100, 100m);

        var result = Detect(Offer(92m), history);

        result.IsLowestInWindow.Should().BeTrue();
    }

    // ---- No / short history ----------------------------------------------------------------------------------

    [Test]
    public void NoHistory_WithStoreDiscountAboveThreshold_ShouldBeLowConfidenceDeal()
    {
        var result = Detect(Offer(60m, original: 100m), PriceHistoryBuilder.At(Now));

        result.IsDeal.Should().BeTrue();
        result.HasEnoughHistory.Should().BeFalse();
        result.MatchedRules.Should().Equal(DetectionRule.StoreDiscountWithoutHistory);
        result.IsLowConfidence.Should().BeTrue();
        result.IsLowestInWindow.Should().BeFalse();
        result.ReferencePrice.Should().Be(100m);
        result.DiscountPct.Should().Be(40m);
        result.Score.Should().Be(15m); // 40×0.6 + 40/2×0.3 − 15
    }

    [Test]
    public void NoHistory_WithStoreDiscountBelowThreshold_ShouldNotBeDeal()
    {
        var result = Detect(Offer(75m, original: 100m), PriceHistoryBuilder.At(Now));

        result.IsDeal.Should().BeFalse();
    }

    [Test]
    public void NoHistory_WithoutOriginalPrice_ShouldNotBeDeal()
    {
        var result = Detect(Offer(10m), PriceHistoryBuilder.At(Now));

        result.IsDeal.Should().BeFalse();
    }

    [Test]
    public void ShortHistory_ShouldOnlyApplyStoreDiscountRule()
    {
        // Only 3 days of data: the drop against those days does not count.
        var history = PriceHistoryBuilder.At(Now).Since(3, 100m);

        var result = Detect(Offer(70m), history);

        result.HasEnoughHistory.Should().BeFalse();
        result.IsDeal.Should().BeFalse();
    }

    [Test]
    public void ShortHistory_WithStoreDiscount_ShouldBeLowConfidenceDeal()
    {
        var history = PriceHistoryBuilder.At(Now).Since(3, 100m, originalPrice: 150m);

        var result = Detect(Offer(90m, original: 150m), history);

        result.IsDeal.Should().BeTrue();
        result.IsLowConfidence.Should().BeTrue();
        result.ReferencePrice.Should().Be(150m);
    }

    // ---- PIX, coupon and discount types ----------------------------------------------------------------------

    [Test]
    public void PixPrice_ShouldBeTheEffectivePrice()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m);

        var result = Detect(Offer(100m, pix: 80m), history);

        result.IsDeal.Should().BeTrue();
        result.EffectivePrice.Should().Be(80m);
        result.CardPrice.Should().Be(100m);
        result.PixPrice.Should().Be(80m);
        result.DiscountTypes.Should().Equal(DiscountType.Pix);
    }

    [Test]
    public void PixPriceInHistory_ShouldBePartOfTheHistoricalEffectivePrice()
    {
        // Always R$ 100 on card / R$ 85 on PIX: R$ 84 on PIX is not a 15% deal.
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m, pixPrice: 85m);

        var result = Detect(Offer(100m, pix: 84m), history);

        result.Median.Should().Be(85m);
        result.IsLowestInWindow.Should().BeTrue();
        result.IsDeal.Should().BeFalse();
    }

    [Test]
    public void CashPaymentStoreType_ShouldReplacePix()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m);

        var result = Detect(Offer(90m, pix: 80m, storeTypes: [DiscountType.CashPayment]), history);

        result.DiscountTypes.Should().Equal(DiscountType.PriceReduced, DiscountType.CashPayment);
    }

    [Test]
    public void Coupon_ShouldBeDiscountedFromCardAndPixPrices()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m);

        var result = Detect(Offer(100m, pix: 90m, coupon: new Coupon("BELEZA10", Percent: 10m)), history);

        result.CardPrice.Should().Be(90m);
        result.PixPrice.Should().Be(81m);
        result.EffectivePrice.Should().Be(81m);
        result.DiscountTypes.Should().Equal(DiscountType.Pix, DiscountType.Coupon);
    }

    [Test]
    public void FixedAmountCoupon_ShouldNeverMakeThePriceZero()
    {
        var result = Detect(Offer(20m, original: 100m, coupon: new Coupon("FREE", Amount: 50m)), PriceHistoryBuilder.At(Now));

        result.EffectivePrice.Should().Be(0.01m);
    }

    [Test]
    public void EventAndStoreTypes_ShouldBeIncluded()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m);

        var result = Detect(Offer(70m, eventName: "Black Friday", storeTypes: [DiscountType.FlashSale, DiscountType.Cashback]), history);

        result.DiscountTypes.Should().Equal(
            DiscountType.PriceReduced, DiscountType.SeasonalEvent, DiscountType.FlashSale, DiscountType.Cashback);
    }

    // ---- Configurable thresholds -----------------------------------------------------------------------------

    [Test]
    public void Thresholds_ShouldComeFromSettings()
    {
        var strict = new DetectionSettings { MinStoreDiscountPctWithoutHistory = 50m, MinHistoryDays = 1 };

        Detect(Offer(60m, original: 100m), PriceHistoryBuilder.At(Now), strict).IsDeal.Should().BeFalse();

        var history = PriceHistoryBuilder.At(Now).Since(2, 100m);
        Detect(Offer(80m), history, strict).HasEnoughHistory.Should().BeTrue();
    }

    [Test]
    public void MedianThreshold_ShouldComeFromSettings()
    {
        var history = PriceHistoryBuilder.At(Now).Since(60, 100m).Then(3, 80m);

        Detect(Offer(80m), history, new DetectionSettings { MinDiscountBelowMedianPct = 25m }).IsDeal.Should().BeFalse();
    }
}
