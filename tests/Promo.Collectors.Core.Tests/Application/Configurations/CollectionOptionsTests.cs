using Microsoft.Extensions.Configuration;
using Promo.Collectors.Core.Application.Configurations;

namespace Promo.Collectors.Core.Tests.Application.Configurations;

[TestFixture]
public class CollectionOptionsTests
{
    private static CollectionOptions Bind(Dictionary<string, string?> values)
        => new ConfigurationBuilder().AddInMemoryCollection(values).Build()
            .GetSection(CollectionOptions.SectionName).Get<CollectionOptions>()!;

    [Test]
    public void Bind_ShouldReadThresholdsWeightsFiltersAndCategories()
    {
        var options = Bind(new()
        {
            ["Collection:IntervalMinutes"] = "90",
            ["Collection:Detection:MinDiscountBelowMedianPct"] = "20",
            ["Collection:Detection:MedianWindowDays"] = "45",
            ["Collection:Score:LowConfidencePenalty"] = "20",
            ["Collection:Filters:MinPrice"] = "15",
            ["Collection:Filters:BlockedWords:0"] = "kit",
            ["Collection:Filters:BlockedWords:1"] = "refil",
            ["Collection:Categories:0:Name"] = "bases",
            ["Collection:Categories:0:SearchTerms:0"] = "base liquida",
            ["Collection:Categories:0:IntervalMinutes"] = "60",
            ["Collection:Categories:0:Emoji"] = "💅",
            ["Collection:Categories:0:BlockedWords:0"] = "pó"
        });

        options.IntervalMinutes.Should().Be(90);
        options.Detection.MinDiscountBelowMedianPct.Should().Be(20m);
        options.Detection.MedianWindowDays.Should().Be(45);
        options.Detection.LowestPriceWindowDays.Should().Be(90, "unset values keep the defaults");
        options.Score.LowConfidencePenalty.Should().Be(20m);
        options.Filters.BlockedWords.Should().Equal("kit", "refil");

        var rules = options.RulesFor(options.Categories.Single());
        rules.Validity.Should().Be(TimeSpan.FromMinutes(60));
        rules.Emoji.Should().Be("💅");
        rules.Filter.MinPrice.Should().Be(15m);
        rules.Filter.BlockedWords.Should().Equal("kit", "refil", "pó");
        rules.Detection.Should().BeSameAs(options.Detection);
    }

    [Test]
    public void RulesFor_WithoutOverrides_ShouldUseGlobalValues()
    {
        var options = new CollectionOptions();

        var rules = options.RulesFor(new CategoryOptions { Name = "batons" });

        rules.Validity.Should().Be(TimeSpan.FromHours(2));
        rules.Emoji.Should().Be(PromotionRules.DefaultEmoji);
        rules.Filter.MinPrice.Should().Be(0m);
    }
}
