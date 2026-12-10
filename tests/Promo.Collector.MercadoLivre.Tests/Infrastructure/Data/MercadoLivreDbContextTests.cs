using Dapper;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Promo.Collector.MercadoLivre.Infrastructure.Data;
using Promo.Collectors.Core.Domain.Products;
using Promo.Collectors.Core.Domain.Promotions;
using Testcontainers.PostgreSql;

namespace Promo.Collector.MercadoLivre.Tests.Infrastructure.Data;

[TestFixture]
[Category("Integration")]
public class MercadoLivreDbContextTests
{
    private PostgreSqlContainer _postgres = null!;
    private NpgsqlDataSource _dataSource = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        _postgres = new PostgreSqlBuilder().WithImage("postgres:17-alpine").Build();
        await _postgres.StartAsync();
        _dataSource = DbContextSetup.BuildDataSource(_postgres.GetConnectionString());

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        await _dataSource.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    private MercadoLivreDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<MercadoLivreDbContext>();
        DbContextSetup.Configure(options, _dataSource);
        return new MercadoLivreDbContext(options.Options);
    }

    private async Task<Product> AddProductAsync(string externalId)
    {
        await using var context = CreateContext();
        var product = Product.Create(externalId, "Base Líquida Matte 30ml", "https://example.com/p", null, "bases", DateTimeOffset.UtcNow).Value;
        context.Products.Add(product);
        await context.SaveChangesAsync();
        return product;
    }

    [Test]
    public async Task Promotion_ShouldRoundTripDiscountTypesStatusAndComputedDiscount()
    {
        var product = await AddProductAsync("MLB0000000001");
        var now = DateTimeOffset.UtcNow;
        var promotion = Promotion.Create(
            product.Id, 100m, 79.90m, 75.90m,
            [DiscountType.Pix, DiscountType.Coupon, DiscountType.SeasonalEvent],
            "BELEZA10", "Black Friday", 3, "mensagem", 30.5m, now, now.AddHours(2)).Value;

        await using (var context = CreateContext())
        {
            context.Promotions.Add(promotion);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var loaded = await context.Promotions.SingleAsync(p => p.Id == promotion.Id);

            loaded.DiscountTypes.Should().Equal(DiscountType.Pix, DiscountType.Coupon, DiscountType.SeasonalEvent);
            loaded.DiscountPct.Should().Be(20.10m);
            loaded.Status.Should().Be(PromotionStatus.AwaitingLink);
            loaded.AffiliateLink.Should().BeNull();
        }

        await using var connection = await _dataSource.OpenConnectionAsync();
        var row = await connection.QuerySingleAsync<(string Status, string Types)>(
            "SELECT status, discount_types::text FROM ml.promotions WHERE id = @Id", new { promotion.Id });

        row.Status.Should().Be("awaiting_link");
        row.Types.Should().Be("{pix,coupon,seasonal_event}");
    }

    [Test]
    public async Task Promotion_ShouldBeQueryableByDiscountType()
    {
        var product = await AddProductAsync("MLB0000000002");
        var now = DateTimeOffset.UtcNow;

        await using (var context = CreateContext())
        {
            context.Promotions.Add(Promotion.Create(product.Id, 50m, 40m, null, [DiscountType.FlashSale],
                null, null, null, "m", 10m, now, now.AddHours(2)).Value);
            await context.SaveChangesAsync();
        }

        await using (var context = CreateContext())
        {
            var found = await context.Promotions
                .Where(p => p.ProductId == product.Id && p.DiscountTypes.Contains(DiscountType.FlashSale))
                .CountAsync();

            found.Should().Be(1);
        }
    }

    [Test]
    public async Task Promotion_SetAffiliateLink_ShouldPersistSentStatus()
    {
        var product = await AddProductAsync("MLB0000000003");
        var now = DateTimeOffset.UtcNow;
        var promotion = Promotion.Create(product.Id, 50m, 40m, null, [DiscountType.PriceReduced],
            null, null, null, "m", 10m, now, now.AddHours(2)).Value;

        await using (var context = CreateContext())
        {
            context.Promotions.Add(promotion);
            await context.SaveChangesAsync();

            promotion.SetAffiliateLink("https://mercadolivre.com/sec/abc", "m + link").IsSuccess.Should().BeTrue();
            await context.SaveChangesAsync();
        }

        await using var connection = await _dataSource.OpenConnectionAsync();
        var status = await connection.QuerySingleAsync<string>(
            "SELECT status FROM ml.promotions WHERE id = @Id", new { promotion.Id });
        status.Should().Be("sent");
    }

    [Test]
    public async Task PriceHistory_ShouldUseCompositeKey()
    {
        var product = await AddProductAsync("MLB0000000004");
        var collectedAt = DateTimeOffset.UtcNow;

        await using var context = CreateContext();
        context.PriceHistory.Add(PriceSnapshot.Create(product.Id, 59.90m, 54.90m, 89.90m, collectedAt).Value);
        context.PriceHistory.Add(PriceSnapshot.Create(product.Id, 49.90m, null, 89.90m, collectedAt.AddHours(2)).Value);
        await context.SaveChangesAsync();

        var history = await context.PriceHistory.Where(h => h.ProductId == product.Id).OrderByDescending(h => h.CollectedAt).ToListAsync();
        history.Select(h => h.Price).Should().Equal(49.90m, 59.90m);
    }

    [Test]
    public async Task Product_ExternalId_ShouldBeUnique()
    {
        await AddProductAsync("MLB0000000005");

        var act = () => AddProductAsync("MLB0000000005");

        await act.Should().ThrowAsync<DbUpdateException>();
    }
}
