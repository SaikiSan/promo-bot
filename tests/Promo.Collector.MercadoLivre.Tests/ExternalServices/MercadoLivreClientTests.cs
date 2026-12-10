using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre;
using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;
using Promo.Collectors.Core.Domain.Promotions;
using ResultStatus = Ardalis.Result.ResultStatus;

namespace Promo.Collector.MercadoLivre.Tests.ExternalServices;

/// <summary>
/// Parsing of the catalog responses. NOTE: the JSON below follows the documented field names
/// (results[].id, buy_box_winner.price/original_price, permalink, pictures[].secure_url); it still has to be
/// confirmed against the live API with real credentials.
/// </summary>
[TestFixture]
public class MercadoLivreClientTests
{
    private FakeHttpMessageHandler _http = null!;
    private Mock<IMercadoLivreAuthService> _auth = null!;
    private MercadoLivreClient _client = null!;

    [SetUp]
    public void SetUp()
    {
        _http = new FakeHttpMessageHandler();
        _auth = new Mock<IMercadoLivreAuthService>();
        _auth.Setup(a => a.GetAccessTokenAsync(false, It.IsAny<CancellationToken>())).ReturnsAsync("APP_USR-token");
        _client = new MercadoLivreClient(
            new HttpClient(_http) { BaseAddress = new Uri("https://api.mercadolibre.com/") },
            _auth.Object,
            Options.Create(new MercadoLivreOptions { ResultsPerTerm = 2, DelayBetweenRequestsMs = 0 }),
            NullLogger<MercadoLivreClient>.Instance);
    }

    [TearDown]
    public void TearDown() => _http.Dispose();

    [Test]
    public async Task Search_ShouldReadCatalogProductsAndBuyBoxPrices()
    {
        _http.Enqueue(HttpStatusCode.OK, """{"results":[{"id":"MLB111"},{"id":"MLB222"}],"paging":{"total":2}}""");
        _http.Enqueue(HttpStatusCode.OK, """
            {"id":"MLB111","name":"Base Líquida Matte 30ml","permalink":"https://www.mercadolivre.com.br/base/p/MLB111",
             "pictures":[{"id":"x","url":"http://img/1.jpg","secure_url":"https://img/1.jpg"}],
             "buy_box_winner":{"item_id":"MLB9","price":79.9,"original_price":129.9,
                               "installments":{"quantity":6,"rate":0},"tags":["lightning_deal","good_quality_thumbnail"]}}
            """);
        _http.Enqueue(HttpStatusCode.OK, """{"id":"MLB222","name":"Base Bastão","buy_box_winner":null}""");
        _http.Enqueue(HttpStatusCode.OK, """{"results":[{"item_id":"MLB8","price":"45.50","original_price":null}]}""");

        var result = await _client.SearchAsync("base liquida", CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _http.Requests.Select(r => r.Url).Should().Equal(
            "/products/search?site_id=MLB&status=active&limit=2&q=base%20liquida",
            "/products/MLB111",
            "/products/MLB222",
            "/products/MLB222/items?limit=1");

        result.Value.Should().HaveCount(2);
        var first = result.Value[0];
        first.ExternalId.Should().Be("MLB111");
        first.Title.Should().Be("Base Líquida Matte 30ml");
        first.Url.Should().Be("https://www.mercadolivre.com.br/base/p/MLB111");
        first.ImageUrl.Should().Be("https://img/1.jpg");
        first.Price.Should().Be(79.9m);
        first.OriginalPrice.Should().Be(129.9m);
        first.InterestFreeInstallments.Should().Be(6);
        first.StoreDiscountTypes.Should().Equal(DiscountType.FlashSale);

        var second = result.Value[1];
        second.Price.Should().Be(45.50m);
        second.OriginalPrice.Should().BeNull();
        second.Url.Should().Be("https://www.mercadolivre.com.br/p/MLB222");
    }

    [Test]
    public async Task Search_ShouldSkipProductsWithoutPrice()
    {
        _http.Enqueue(HttpStatusCode.OK, """{"results":[{"id":"MLB333"}]}""");
        _http.Enqueue(HttpStatusCode.OK, """{"id":"MLB333","name":"Sem estoque"}""");
        _http.Enqueue(HttpStatusCode.OK, """{"results":[]}""");

        var result = await _client.SearchAsync("x", CancellationToken.None);

        result.Value.Should().BeEmpty();
    }

    [Test]
    public async Task Search_WhenNotAuthorized_ShouldNotCallTheApi()
    {
        _auth.Setup(a => a.GetAccessTokenAsync(false, It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);

        var result = await _client.SearchAsync("x", CancellationToken.None);

        result.Status.Should().Be(ResultStatus.Unavailable);
        result.Errors.Single().Should().Contain("/auth/mercadolivre/login");
        _http.Requests.Should().BeEmpty();
    }

    [Test]
    public async Task Search_WhenForbidden_ShouldBeUnavailableWithAHint()
    {
        _http.Enqueue(HttpStatusCode.Forbidden, """{"message":"forbidden","status":403}""");

        var result = await _client.SearchAsync("x", CancellationToken.None);

        result.Status.Should().Be(ResultStatus.Unavailable);
        result.Errors.Single().Should().Contain("403").And.Contain("/auth/mercadolivre/status");
    }

    [TestCase("""{"price":100,"original_price":100}""", 100, null)]
    [TestCase("""{"price":100,"original_price":90}""", 100, null)]
    [TestCase("""{"price":"89.90","original_price":"120"}""", 89.90, 120)]
    public void ReadPrices_ShouldIgnoreOriginalPriceNotAboveThePrice(string json, decimal price, decimal? original)
    {
        var prices = MercadoLivreClient.ReadPrices(JsonDocument.Parse(json).RootElement)!;

        prices.Price.Should().Be(price);
        prices.OriginalPrice.Should().Be(original);
    }

    [TestCase("""{"price":0}""")]
    [TestCase("""{"price":null}""")]
    [TestCase("""{}""")]
    public void ReadPrices_WithoutValidPrice_ShouldBeNull(string json)
    {
        MercadoLivreClient.ReadPrices(JsonDocument.Parse(json).RootElement).Should().BeNull();
    }

    [Test]
    public void ReadPrices_InstallmentsWithInterest_ShouldBeIgnored()
    {
        var prices = MercadoLivreClient.ReadPrices(JsonDocument.Parse("""{"price":100,"installments":{"quantity":10,"rate":12.5}}""").RootElement)!;

        prices.InterestFreeInstallments.Should().BeNull();
    }
}
