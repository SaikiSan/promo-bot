using Promo.Collectors.Core.Domain.Promotions.Messages;

namespace Promo.Collectors.Core.Tests.Domain.Promotions.Messages;

[TestFixture]
public class PromotionMessageFormatterTests
{
    private const string Link = "https://mercadolivre.com/sec/abc123";

    private static PromotionMessage Message(
        bool pix = false, bool installments = false, bool coupon = false, bool seasonalEvent = false, bool lowest = false)
    {
        var types = new List<DiscountType> { DiscountType.PriceReduced };
        if (pix) types.Add(DiscountType.Pix);
        if (coupon) types.Add(DiscountType.Coupon);
        if (seasonalEvent) types.Add(DiscountType.SeasonalEvent);

        return new PromotionMessage(
            ProductName: "Base Líquida Matte Alta Cobertura 30ml",
            OriginalValue: 129.90m,
            FinalValue: pix ? 84.90m : 89.90m,
            CardPrice: 89.90m,
            PixValue: pix ? 84.90m : null,
            DiscountTypes: types,
            CouponCode: coupon ? "BELEZA10" : null,
            EventName: seasonalEvent ? "Black Friday" : null,
            InterestFreeInstallments: installments ? (short)3 : null,
            IsLowestInWindow: lowest);
    }

    [Test]
    public void Format_WithAllOptionalLines_ShouldMatchTheLayout()
    {
        var text = PromotionMessageFormatter.Format(
            Message(pix: true, installments: true, coupon: true, seasonalEvent: true, lowest: true), Link);

        text.Should().Be("""
            💄 Base Líquida Matte Alta Cobertura 30ml

            ~R$ 129,90~ ➜ *R$ 84,90* (-35%)
            💸 *R$ 84,90 no PIX*
            💳 ou 3x de R$ 29,97 sem juros
            🎟️ Cupom: BELEZA10
            🔥 Black Friday
            📉 Menor preço dos últimos 90 dias

            🛒 https://mercadolivre.com/sec/abc123
            """.ReplaceLineEndings("\n"));
    }

    [Test]
    public void Format_WithoutOptionalLinesAndLink_ShouldOnlyHaveNameAndPrices()
    {
        PromotionMessageFormatter.Format(Message()).Should().Be("""
            💄 Base Líquida Matte Alta Cobertura 30ml

            ~R$ 129,90~ ➜ *R$ 89,90* (-31%)
            """.ReplaceLineEndings("\n"));
    }

    /// <summary>Every combination of the 5 optional lines (2⁵ = 32 cases), with and without link.</summary>
    [Test, Combinatorial]
    public void Format_ShouldShowEachOptionalLineOnlyWhenItsDataExists(
        [Values] bool pix, [Values] bool installments, [Values] bool coupon, [Values] bool seasonalEvent, [Values] bool lowest,
        [Values] bool withLink)
    {
        var lines = PromotionMessageFormatter
            .Format(Message(pix, installments, coupon, seasonalEvent, lowest), withLink ? Link : null)
            .Split('\n');

        var expected = new List<string?>
        {
            "💄 Base Líquida Matte Alta Cobertura 30ml",
            "",
            pix ? "~R$ 129,90~ ➜ *R$ 84,90* (-35%)" : "~R$ 129,90~ ➜ *R$ 89,90* (-31%)",
            pix ? "💸 *R$ 84,90 no PIX*" : null,
            installments ? "💳 ou 3x de R$ 29,97 sem juros" : null,
            coupon ? "🎟️ Cupom: BELEZA10" : null,
            seasonalEvent ? "🔥 Black Friday" : null,
            lowest ? PromotionMessageFormatter.LowestPriceLine : null,
            withLink ? "" : null,
            withLink ? $"🛒 {Link}" : null
        };

        lines.Should().Equal(expected.Where(l => l is not null));
    }

    [Test]
    public void CashPayment_ShouldBeShownAsUpfront()
    {
        var message = Message(pix: true) with { DiscountTypes = [DiscountType.PriceReduced, DiscountType.CashPayment] };

        PromotionMessageFormatter.Format(message).Should().Contain("💸 *R$ 84,90 à vista*");
    }

    [Test]
    public void PixLine_ShouldRequireThePixValue()
    {
        var message = Message() with { DiscountTypes = [DiscountType.Pix] };

        PromotionMessageFormatter.Format(message).Should().NotContain("💸");
    }

    [TestCase(DiscountType.Coupon, "🎟️")]
    [TestCase(DiscountType.SeasonalEvent, "🔥")]
    public void CouponAndEventLines_ShouldRequireTheirDiscountType(DiscountType missingType, string marker)
    {
        var message = Message(coupon: true, seasonalEvent: true);
        message = message with { DiscountTypes = message.DiscountTypes.Where(t => t != missingType).ToList() };

        PromotionMessageFormatter.Format(message).Should().NotContain(marker);
    }

    [Test]
    public void SingleInstallment_ShouldNotBeShown()
    {
        PromotionMessageFormatter.Format(Message() with { InterestFreeInstallments = 1 }).Should().NotContain("💳");
    }

    [TestCase(0.5, "R$ 0,50")]
    [TestCase(9.9, "R$ 9,90")]
    [TestCase(1234.56, "R$ 1.234,56")]
    [TestCase(1234567.8, "R$ 1.234.567,80")]
    [TestCase(19.995, "R$ 20,00")]
    public void Money_ShouldUseBrazilianFormat(decimal value, string expected)
    {
        PromotionMessageFormatter.Money(value).Should().Be(expected);
    }

    [Test]
    public void LongProductName_ShouldBeCutAtAWordBoundary()
    {
        const string name = "Paleta de Sombras Profissional 35 Cores Matte e Cintilantes Alta Pigmentação Longa Duração Vegana";

        var formatted = PromotionMessageFormatter.FormatProductName(name);

        formatted.Should().Be("Paleta de Sombras Profissional 35 Cores Matte e Cintilantes Alta Pigmentação…");
        formatted.Length.Should().BeLessThanOrEqualTo(PromotionMessageFormatter.ProductNameMaxLength);
    }

    [Test]
    public void ProductName_ShouldNotBreakWhatsAppFormatting()
    {
        PromotionMessageFormatter.FormatProductName("  Batom *Matte*   ~Vermelho~ _Intenso_ ")
            .Should().Be("Batom Matte Vermelho Intenso");
    }

    [Test]
    public void Emoji_ShouldComeFromTheMessage()
    {
        PromotionMessageFormatter.Format(Message() with { Emoji = "💅" }).Should().StartWith("💅 Base");
    }

    [Test]
    public void AppendAffiliateLink_ShouldBeEquivalentToFormattingWithTheLink()
    {
        var data = Message(pix: true, lowest: true);

        PromotionMessageFormatter.AppendAffiliateLink(PromotionMessageFormatter.Format(data), Link)
            .Should().Be(PromotionMessageFormatter.Format(data, Link));
    }

    [Test]
    public void AppendAffiliateLink_ShouldReplaceAnExistingLink()
    {
        var withOldLink = PromotionMessageFormatter.Format(Message(), "https://old.link");

        PromotionMessageFormatter.AppendAffiliateLink(withOldLink, Link)
            .Should().Be(PromotionMessageFormatter.Format(Message(), Link));
    }
}
