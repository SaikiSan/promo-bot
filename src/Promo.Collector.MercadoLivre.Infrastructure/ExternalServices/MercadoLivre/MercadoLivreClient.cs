using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Promo.Collectors.Core.Domain.Promotions;
using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;

namespace Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre;

/// <summary>
/// Reads prices from the Mercado Livre <b>catalog</b>:
///   1. GET products/search?site_id=MLB&amp;status=active&amp;q={term}&amp;limit={n} → catalog product ids;
///   2. GET products/{id} → name, permalink, pictures and the buy box winner (price, original_price);
///   3. fallback GET products/{id}/items?limit=1 when there is no buy box winner.
/// The listing search (sites/MLB/search) and items of other sellers (items/{id}) are blocked for third-party apps,
/// so the catalog is the supported way to read prices. Parsing is tolerant: missing fields become null and a product
/// without price is skipped. Every call requires an OAuth access token (added by the delegating handler).
/// </summary>
internal sealed class MercadoLivreClient(
    HttpClient httpClient,
    IMercadoLivreAuthService authService,
    IOptions<MercadoLivreOptions> options,
    ILogger<MercadoLivreClient> logger) : IStoreClient
{
    private MercadoLivreOptions Settings => options.Value;

    public string StoreName => MercadoLivreOptions.StoreName;

    public async Task<Result<IReadOnlyList<StoreListing>>> SearchAsync(string term, CancellationToken cancellationToken)
    {
        // Every endpoint requires a token: do not hammer the API with requests that will be refused.
        if (await authService.GetAccessTokenAsync(forceRefresh: false, cancellationToken) is null)
            return Result.Unavailable("Mercado Livre is not authorized yet. Open /auth/mercadolivre/login (see GET /auth/mercadolivre/status).");

        var searchUrl = $"products/search?site_id={Settings.SiteId}&status=active&limit={Settings.ResultsPerTerm}&q={Uri.EscapeDataString(term)}";
        var search = await GetJsonAsync(searchUrl, cancellationToken);
        if (!search.IsSuccess)
            return Result.Unavailable(search.Errors.ToArray());

        using var searchDocument = search.Value;
        var productIds = ReadSearchResultIds(searchDocument.RootElement);

        var listings = new List<StoreListing>(productIds.Count);
        foreach (var productId in productIds)
        {
            await Task.Delay(Settings.DelayBetweenRequestsMs, cancellationToken);

            var listing = await ReadProductAsync(productId, cancellationToken);
            if (listing is not null)
                listings.Add(listing);
        }

        return Result.Success<IReadOnlyList<StoreListing>>(listings);
    }

    private async Task<StoreListing?> ReadProductAsync(string productId, CancellationToken cancellationToken)
    {
        var product = await GetJsonAsync($"products/{Uri.EscapeDataString(productId)}", cancellationToken);
        if (!product.IsSuccess)
        {
            logger.LogWarning("Produto {ProductId} ignorado: {Errors}", productId, string.Join("; ", product.Errors));
            return null;
        }

        using var productDocument = product.Value;
        var root = productDocument.RootElement;

        var prices = root.TryGetProperty("buy_box_winner", out var winner) && winner.ValueKind == JsonValueKind.Object
            ? ReadPrices(winner)
            : null;

        if (prices is null)
        {
            await Task.Delay(Settings.DelayBetweenRequestsMs, cancellationToken);
            prices = await ReadFirstItemPricesAsync(productId, cancellationToken);
        }

        if (prices is null)
        {
            logger.LogDebug("Produto {ProductId} sem preço disponível no catálogo", productId);
            return null;
        }

        var name = GetString(root, "name");
        if (string.IsNullOrWhiteSpace(name))
            return null;

        return new StoreListing(
            ExternalId: GetString(root, "id") ?? productId,
            Title: name,
            Url: GetString(root, "permalink") ?? $"https://www.mercadolivre.com.br/p/{productId}",
            ImageUrl: ReadFirstPicture(root),
            Price: prices.Price,
            PixPrice: null,
            OriginalPrice: prices.OriginalPrice,
            Coupon: null,
            EventName: null,
            InterestFreeInstallments: prices.InterestFreeInstallments,
            StoreDiscountTypes: prices.DiscountTypes);
    }

    private async Task<ItemPrices?> ReadFirstItemPricesAsync(string productId, CancellationToken cancellationToken)
    {
        var items = await GetJsonAsync($"products/{Uri.EscapeDataString(productId)}/items?limit=1", cancellationToken);
        if (!items.IsSuccess)
            return null;

        using var document = items.Value;
        return document.RootElement.TryGetProperty("results", out var results)
               && results.ValueKind == JsonValueKind.Array
               && results.GetArrayLength() > 0
            ? ReadPrices(results[0])
            : null;
    }

    internal static List<string> ReadSearchResultIds(JsonElement root)
    {
        if (!root.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array)
            return [];

        return results.EnumerateArray()
            .Select(r => GetString(r, "id"))
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id!)
            .Distinct()
            .ToList();
    }

    internal sealed record ItemPrices(
        decimal Price,
        decimal? OriginalPrice,
        short? InterestFreeInstallments,
        IReadOnlyCollection<DiscountType> DiscountTypes);

    /// <summary>Reads a buy box winner or catalog item: price, original_price, installments and deal tags.</summary>
    internal static ItemPrices? ReadPrices(JsonElement item)
    {
        if (GetDecimal(item, "price") is not { } price || price <= 0)
            return null;

        var original = GetDecimal(item, "original_price");
        if (original <= price)
            original = null;

        short? installments = null;
        if (item.TryGetProperty("installments", out var inst) && inst.ValueKind == JsonValueKind.Object
            && GetDecimal(inst, "quantity") is { } quantity and > 1
            && GetDecimal(inst, "rate") is 0m)
        {
            installments = (short)Math.Min(quantity, short.MaxValue);
        }

        var types = new List<DiscountType>();
        if (item.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Array)
        {
            foreach (var tag in tags.EnumerateArray().Select(t => t.ValueKind == JsonValueKind.String ? t.GetString() : null))
            {
                switch (tag)
                {
                    case "lightning_deal":
                        types.Add(DiscountType.FlashSale);
                        break;
                    case "deal_of_the_day":
                        types.Add(DiscountType.DealOfTheDay);
                        break;
                }
            }
        }

        return new ItemPrices(price, original, installments, types.Distinct().ToList());
    }

    private static string? ReadFirstPicture(JsonElement root)
    {
        if (root.TryGetProperty("pictures", out var pictures) && pictures.ValueKind == JsonValueKind.Array)
        {
            foreach (var picture in pictures.EnumerateArray())
            {
                var url = GetString(picture, "secure_url") ?? GetString(picture, "url");
                if (!string.IsNullOrWhiteSpace(url))
                    return url;
            }
        }

        return GetString(root, "thumbnail");
    }

    private async Task<Result<JsonDocument>> GetJsonAsync(string url, CancellationToken cancellationToken)
    {
        if (httpClient.BaseAddress is null)
            return Result.Unavailable("MercadoLivre:ApiBaseUrl is not configured.");

        try
        {
            using var response = await httpClient.GetAsync(url, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
                return Result.Success(await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken));
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var message = response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                ? $"Mercado Livre refused {url} ({(int)response.StatusCode}). Check the authorization (GET /auth/mercadolivre/status). {Truncate(body)}"
                : $"Mercado Livre returned {(int)response.StatusCode} for {url}. {Truncate(body)}";

            logger.LogWarning("{Message}", message);
            return Result.Unavailable(message);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Falha ao chamar o Mercado Livre em {Url}", url);
            return Result.Unavailable($"Could not read {url}: {ex.Message}");
        }
    }

    private static string? GetString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static decimal? GetDecimal(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetDecimal(out var number) => number,
            JsonValueKind.String when decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) => parsed,
            _ => null
        };
    }

    private static string Truncate(string value) => value.Length <= 300 ? value : value[..300];
}
