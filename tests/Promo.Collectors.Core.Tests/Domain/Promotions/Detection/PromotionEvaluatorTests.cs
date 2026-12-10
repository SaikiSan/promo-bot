using Promo.Collectors.Core.Domain.Products;

namespace Promo.Collectors.Core.Tests.Domain.Promotions.Detection;

[TestFixture]
public class PromotionEvaluatorTests
{
    private static readonly DateTimeOffset Now = PriceHistoryBuilder.Now;

    private static readonly PromotionRules Rules = new(
        new DetectionSettings(),
        new ScoreSettings(),
        new FilterSettings { MinPrice = 10m, BlockedWords = ["kit"] },
        TimeSpan.FromHours(2));

    private static Product NewProduct(string name = "Máscara de Cílios Volume Extremo")
    {
        var product = Product.Create("MLB123", name, "https://example.com/p", null, "mascaras", Now.AddDays(-60)).Value;
        product.Id = PriceHistoryBuilder.ProductId;
        return product;
    }

    private static List<PriceSnapshot> History() => PriceHistoryBuilder.At(Now).Since(60, 100m).Build();

    [Test]
    public void RealDeal_ShouldCreatePromotionAwaitingLink()
    {
        var offer = new ObservedOffer(80m, 75m, 150m, Now, InterestFreeInstallments: 4);

        var evaluation = PromotionEvaluator.Evaluate(NewProduct(), offer, History(), null, Rules);

        evaluation.Outcome.Should().Be(EvaluationOutcome.Created);
        var promotion = evaluation.Promotion!;
        promotion.ProductId.Should().Be(PriceHistoryBuilder.ProductId);
        promotion.OriginalValue.Should().Be(100m);
        promotion.FinalValue.Should().Be(75m);
        promotion.PixValue.Should().Be(75m);
        promotion.DiscountTypes.Should().Equal(DiscountType.PriceReduced, DiscountType.Pix);
        promotion.InterestFreeInstallments.Should().Be(4);
        promotion.Score.Should().Be(28.75m); // 25×0.6 + 25/2×0.3 + 10
        promotion.Status.Should().Be(PromotionStatus.AwaitingLink);
        promotion.AffiliateLink.Should().BeNull();
        promotion.CreatedAt.Should().Be(Now);
        promotion.ExpiresAt.Should().Be(Now.AddHours(2));
        promotion.Message.Should().Be("""
            💄 Máscara de Cílios Volume Extremo

            ~R$ 100,00~ ➜ *R$ 75,00* (-25%)
            💸 *R$ 75,00 no PIX*
            💳 ou 4x de R$ 20,00 sem juros
            📉 Menor preço dos últimos 90 dias
            """.ReplaceLineEndings("\n"));
    }

    [Test]
    public void BlockedWord_ShouldBeFiltered()
    {
        var evaluation = PromotionEvaluator.Evaluate(NewProduct("Kit Máscara de Cílios"), new ObservedOffer(50m, null, null, Now), History(), null, Rules);

        evaluation.Outcome.Should().Be(EvaluationOutcome.Filtered);
        evaluation.Filter.Should().Be(FilterResult.BlockedWord);
    }

    [Test]
    public void CheapProduct_ShouldBeFiltered()
    {
        var evaluation = PromotionEvaluator.Evaluate(NewProduct(), new ObservedOffer(5m, null, null, Now), History(), null, Rules);

        evaluation.Filter.Should().Be(FilterResult.BelowMinimumPrice);
    }

    [Test]
    public void NoDeal_ShouldNotCreatePromotion()
    {
        var evaluation = PromotionEvaluator.Evaluate(NewProduct(), new ObservedOffer(100m, null, 200m, Now), History(), null, Rules);

        evaluation.Outcome.Should().Be(EvaluationOutcome.NotADeal);
        evaluation.Promotion.Should().BeNull();
        evaluation.Detection!.Median.Should().Be(100m);
    }

    [Test]
    public void RecentPromotionAtTheSamePrice_ShouldBeDuplicate()
    {
        var last = PromotionEvaluator.Evaluate(NewProduct(), new ObservedOffer(80m, null, null, Now.AddHours(-2)), History(), null, Rules).Promotion;

        var evaluation = PromotionEvaluator.Evaluate(NewProduct(), new ObservedOffer(80m, null, null, Now), History(), last, Rules);

        evaluation.Outcome.Should().Be(EvaluationOutcome.Duplicate);
    }

    [Test]
    public void Emoji_ShouldComeFromTheRules()
    {
        var evaluation = PromotionEvaluator.Evaluate(
            NewProduct(), new ObservedOffer(80m, null, null, Now), History(), null, Rules with { Emoji = "💅" });

        evaluation.Promotion!.Message.Should().StartWith("💅 ");
    }
}
