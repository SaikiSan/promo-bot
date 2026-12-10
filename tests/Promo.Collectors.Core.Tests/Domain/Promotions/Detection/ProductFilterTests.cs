namespace Promo.Collectors.Core.Tests.Domain.Promotions.Detection;

[TestFixture]
public class ProductFilterTests
{
    private static readonly FilterSettings Settings = new()
    {
        MinPrice = 10m,
        BlockedWords = ["kit", "refil", "amostra", "usado", "pincéis"]
    };

    [TestCase("Kit 3 Batons Matte")]
    [TestCase("Base Líquida - REFIL 30ml")]
    [TestCase("Máscara de cílios (amostra grátis)")]
    [TestCase("Paleta de sombras usado")]
    [TestCase("Conjunto de PINCEIS")]
    public void BlockedWord_ShouldBeFiltered(string name)
    {
        ProductFilter.Check(name, 50m, Settings).Should().Be(FilterResult.BlockedWord);
    }

    [TestCase("Batom Kitty Rosa")]
    [TestCase("Base Refiller Pro")]
    [TestCase("Corretivo Líquido Alta Cobertura")]
    public void WordsContainingABlockedWord_ShouldBeAllowed(string name)
    {
        ProductFilter.Check(name, 50m, Settings).Should().Be(FilterResult.Allowed);
    }

    [Test]
    public void PriceBelowMinimum_ShouldBeFiltered()
    {
        ProductFilter.Check("Batom", 9.99m, Settings).Should().Be(FilterResult.BelowMinimumPrice);
        ProductFilter.Check("Batom", 10m, Settings).Should().Be(FilterResult.Allowed);
    }

    [Test]
    public void EmptySettings_ShouldAllowEverything()
    {
        ProductFilter.Check("Kit", 0.5m, new FilterSettings()).Should().Be(FilterResult.Allowed);
    }
}
