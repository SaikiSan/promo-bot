namespace Promo.Collectors.Core.Tests.Domain.Promotions.Detection;

[TestFixture]
public class PromotionScoreTests
{
    private static readonly ScoreSettings Settings = new();

    [TestCase(20, 20, false, false, 15)]      // 12 + 3
    [TestCase(20, 20, true, false, 25)]       // + 10
    [TestCase(40, 40, false, true, 15)]       // 24 + 6 − 15
    [TestCase(30, 500, false, false, 48)]     // 18 + 200/2×0.3 (savings capped at 200)
    [TestCase(10.55, 7.31, false, false, 7.43)] // 6.33 + 1.0965
    public void Calculate_ShouldFollowTheFormula(decimal pct, decimal savings, bool lowest, bool lowConfidence, decimal expected)
    {
        PromotionScore.Calculate(pct, savings, lowest, lowConfidence, Settings).Should().Be(expected);
    }

    [Test]
    public void Calculate_ShouldUseConfiguredWeights()
    {
        var settings = new ScoreSettings { DiscountWeight = 1m, SavingsWeight = 0m, LowestPriceBonus = 5m };

        PromotionScore.Calculate(20m, 20m, true, false, settings).Should().Be(25m);
    }
}
