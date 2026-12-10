using Microsoft.EntityFrameworkCore;
using Promo.Collectors.Core.Application.Common.Interfaces;
using Promo.Collectors.Core.Application.Features.Collections.Commands;
using Promo.Collectors.Core.Application.Features.Promotions.Commands;
using Promo.Collectors.Core.Application.Features.Promotions.Queries;
using Promo.Collectors.Core.Domain.Products;
using Promo.Collectors.Core.Domain.Promotions;
using Promo.Contracts.Promotions;
using ResultStatus = Ardalis.Result.ResultStatus;

namespace Promo.Collector.MercadoLivre.Tests.Application;

/// <summary>End to end through MediatR, EF, Dapper and Postgres, with a fake store.</summary>
[TestFixture]
[Category("Integration")]
public class CollectorFlowTests
{
    private CollectorHost _host = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp() => _host = await CollectorHost.StartAsync();

    [OneTimeTearDown]
    public async Task OneTimeTearDown() => await _host.DisposeAsync();

    [SetUp]
    public void SetUp()
    {
        _host.Store.Clear();
        _host.Bus.Published.Clear();
    }

    private DateTimeOffset Now => _host.Clock.GetUtcNow();

    private static StoreListing Listing(string id, string title, decimal price, decimal? original = null, short? installments = null)
        => new(id, title, $"https://www.mercadolivre.com.br/p/{id}", $"https://img/{id}.jpg", price,
            OriginalPrice: original, InterestFreeInstallments: installments);

    private Task<Product> SeedProductWithHistoryAsync(string externalId, decimal price, int daysAgo)
        => _host.WithDbAsync(async db =>
        {
            var product = Product.Create(externalId, $"Base {externalId}", $"https://www.mercadolivre.com.br/p/{externalId}",
                $"https://img/{externalId}.jpg", "bases", Now.AddDays(-daysAgo)).Value;
            db.Products.Add(product);
            await db.SaveChangesAsync();
            db.PriceHistory.Add(PriceSnapshot.Create(product.Id, price, null, null, Now.AddDays(-daysAgo)).Value);
            await db.SaveChangesAsync();
            return product;
        });

    /// <summary>R$ 100 for 60 days, now R$ 80: a real deal awaiting the affiliate link.</summary>
    private async Task<Promotion> CreatePromotionAsync(string externalId)
    {
        var product = await SeedProductWithHistoryAsync(externalId, 100m, 60);
        _host.Store.Set("base liquida", Listing(externalId, product.Name, 80m, installments: 4));

        var result = await _host.SendAsync(new CollectCategoryCommand("bases"));
        result.Value.PromotionsCreated.Should().Be(1);

        return await _host.WithDbAsync(db => db.Promotions.AsNoTracking().SingleAsync(p => p.ProductId == product.Id));
    }

    [Test]
    public async Task Collect_ShouldStoreNewProductsAndOnlyCreateLowConfidencePromotionsForStrongStoreDiscounts()
    {
        _host.Store.Set("base liquida",
            Listing("MLB-A1", "Base Líquida A", 50m, original: 100m),
            Listing("MLB-A2", "Base Líquida B", 90m, original: 100m),
            Listing("MLB-A3", "Kit Base Líquida", 50m, original: 100m),
            Listing("MLB-A4", "Base Líquida Barata", 5m, original: 100m));
        _host.Store.Set("base matte", Listing("MLB-A1", "Base Líquida A", 50m, original: 100m));

        var result = await _host.SendAsync(new CollectCategoryCommand("bases"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(new
        {
            Category = "bases", Terms = 2, FailedTerms = 0, Listings = 4, Filtered = 2, NewProducts = 2,
            PriceChanges = 2, PromotionsCreated = 1, NotADeal = 1, Duplicates = 0, Errors = 0
        });

        var products = await _host.WithDbAsync(db => db.Products.Where(p => p.ExternalId.StartsWith("MLB-A")).Select(p => p.ExternalId).ToListAsync());
        products.Should().BeEquivalentTo("MLB-A1", "MLB-A2");

        var promotion = await _host.WithDbAsync(db => db.Promotions.AsNoTracking()
            .SingleAsync(p => db.Products.Any(pr => pr.Id == p.ProductId && pr.ExternalId == "MLB-A1")));
        promotion.Status.Should().Be(PromotionStatus.AwaitingLink);
        promotion.OriginalValue.Should().Be(100m);
        promotion.FinalValue.Should().Be(50m);
        promotion.DiscountPct.Should().Be(50m);
        promotion.Score.Should().Be(22.5m); // 50×0.6 + 50/2×0.3 − 15 (low confidence)
        promotion.ExpiresAt.Should().Be(Now.AddMinutes(120));
    }

    [Test]
    public async Task Collect_ShouldOnlyRecordHistoryWhenThePriceChanges()
    {
        _host.Store.Set("base liquida", Listing("MLB-B1", "Base B1", 60m));

        (await _host.SendAsync(new CollectCategoryCommand("bases"))).Value.PriceChanges.Should().Be(1);
        _host.Clock.Advance(TimeSpan.FromHours(2));
        (await _host.SendAsync(new CollectCategoryCommand("bases"))).Value.PriceChanges.Should().Be(0);
        _host.Store.Set("base liquida", Listing("MLB-B1", "Base B1", 58m));
        _host.Clock.Advance(TimeSpan.FromHours(2));
        (await _host.SendAsync(new CollectCategoryCommand("bases"))).Value.PriceChanges.Should().Be(1);

        var prices = await _host.WithDbAsync(db => db.PriceHistory
            .Where(h => db.Products.Any(p => p.Id == h.ProductId && p.ExternalId == "MLB-B1"))
            .OrderBy(h => h.CollectedAt).Select(h => h.Price).ToListAsync());
        prices.Should().Equal(60m, 58m);
    }

    [Test]
    public async Task Collect_RealDrop_ShouldCreatePromotionWithMessage_AndDedupTheNextRun()
    {
        var promotion = await CreatePromotionAsync("MLB-C1");

        promotion.OriginalValue.Should().Be(100m);
        promotion.FinalValue.Should().Be(80m);
        promotion.DiscountTypes.Should().Equal(DiscountType.PriceReduced);
        promotion.Message.Should().Be("""
            💄 Base MLB-C1

            ~R$ 100,00~ ➜ *R$ 80,00* (-20%)
            💳 ou 4x de R$ 20,00 sem juros
            📉 Menor preço dos últimos 90 dias
            """.ReplaceLineEndings("\n"));

        _host.Clock.Advance(TimeSpan.FromHours(1));
        var again = await _host.SendAsync(new CollectCategoryCommand("bases"));

        again.Value.Duplicates.Should().Be(1);
        again.Value.PromotionsCreated.Should().Be(0);
    }

    [Test]
    public async Task Query_AwaitingLink_ShouldListPromotionsWithWhatIsNeededToGenerateTheLink()
    {
        var promotion = await CreatePromotionAsync("MLB-D1");

        var result = await _host.SendAsync(new PromotionGetWithPaginationQuery(PageSize: 100, Status: "awaiting_link", Category: "bases"));

        result.IsSuccess.Should().BeTrue();
        var item = result.Value.Items.Single(i => i.Id == promotion.Id);
        item.ProductExternalId.Should().Be("MLB-D1");
        item.ProductUrl.Should().Be("https://www.mercadolivre.com.br/p/MLB-D1");
        item.ProductImageUrl.Should().Be("https://img/MLB-D1.jpg");
        item.DiscountTypes.Should().Equal("price_reduced");
        item.DiscountPct.Should().Be(20m);
        item.Status.Should().Be("awaiting_link");
        item.CreatedAt.Should().Be(promotion.CreatedAt);
        item.ExpiresAt.Should().Be(promotion.ExpiresAt);
        item.Message.Should().Be(promotion.Message);
    }

    [Test]
    public async Task Query_WithUnknownStatus_ShouldBeInvalid()
    {
        var result = await _host.SendAsync(new PromotionGetWithPaginationQuery(Status: "aguardando_link"));

        result.Status.Should().Be(ResultStatus.Invalid);
    }

    [Test]
    public async Task SetAffiliateLink_ShouldRegenerateMessage_MarkAsSent_AndPublishPromotionFound()
    {
        var promotion = await CreatePromotionAsync("MLB-E1");
        const string link = "https://mercadolivre.com/sec/1a2b3c";

        var result = await _host.SendAsync(new PromotionSetAffiliateLinkCommand(promotion.Id, link));

        result.IsSuccess.Should().BeTrue();
        var saved = await _host.WithDbAsync(db => db.Promotions.AsNoTracking().SingleAsync(p => p.Id == promotion.Id));
        saved.Status.Should().Be(PromotionStatus.Sent);
        saved.AffiliateLink.Should().Be(link);
        saved.Message.Should().Be(promotion.Message + "\n\n🛒 " + link);

        _host.Bus.Published.Should().ContainSingle().Which.Should().BeEquivalentTo(new PromotionFound(
            "mercadolivre", promotion.Id, "MLB-E1", promotion.Score, saved.Message,
            "https://img/MLB-E1.jpg", link, promotion.ExpiresAt));

        var again = await _host.SendAsync(new PromotionSetAffiliateLinkCommand(promotion.Id, link));
        again.Status.Should().Be(ResultStatus.Invalid);
        _host.Bus.Published.Should().HaveCount(1);
    }

    [TestCase("")]
    [TestCase("not a url")]
    [TestCase("ftp://mercadolivre.com/x")]
    public async Task SetAffiliateLink_WithInvalidLink_ShouldBeInvalid(string link)
    {
        var result = await _host.SendAsync(new PromotionSetAffiliateLinkCommand(1, link));

        result.Status.Should().Be(ResultStatus.Invalid);
    }

    [Test]
    public async Task SetAffiliateLink_UnknownPromotion_ShouldBeNotFound()
    {
        var result = await _host.SendAsync(new PromotionSetAffiliateLinkCommand(999_999, "https://mercadolivre.com/sec/x"));

        result.Status.Should().Be(ResultStatus.NotFound);
    }

    [Test]
    public async Task SetAffiliateLink_AfterExpiration_ShouldExpireAndNotPublish()
    {
        var promotion = await CreatePromotionAsync("MLB-F1");
        _host.Clock.Advance(TimeSpan.FromHours(3));

        var result = await _host.SendAsync(new PromotionSetAffiliateLinkCommand(promotion.Id, "https://mercadolivre.com/sec/x"));

        result.Status.Should().Be(ResultStatus.Invalid);
        result.ValidationErrors.Should().ContainSingle(e => e.ErrorCode == PromotionErrors.Expired.Code);
        (await _host.WithDbAsync(db => db.Promotions.AsNoTracking().SingleAsync(p => p.Id == promotion.Id)))
            .Status.Should().Be(PromotionStatus.Expired);
        _host.Bus.Published.Should().BeEmpty();
    }

    [Test]
    public async Task ExpireCommand_ShouldExpireOverduePromotionsAwaitingLink()
    {
        var promotion = await CreatePromotionAsync("MLB-G1");
        _host.Clock.Advance(TimeSpan.FromHours(3));

        var expired = await _host.SendAsync(new PromotionsExpireCommand());

        expired.Value.Should().BeGreaterThanOrEqualTo(1);
        (await _host.WithDbAsync(db => db.Promotions.AsNoTracking().SingleAsync(p => p.Id == promotion.Id)))
            .Status.Should().Be(PromotionStatus.Expired);
    }

    [Test]
    public async Task Collect_WhenEverySearchFails_ShouldBeUnavailable()
    {
        _host.Store.FailingTerms.UnionWith(["base liquida", "base matte"]);

        var result = await _host.SendAsync(new CollectCategoryCommand("bases"));

        result.Status.Should().Be(ResultStatus.Unavailable);
    }

    [Test]
    public async Task Collect_UnknownCategory_ShouldBeNotFound()
    {
        (await _host.SendAsync(new CollectCategoryCommand("perfumes"))).Status.Should().Be(ResultStatus.NotFound);
    }
}
