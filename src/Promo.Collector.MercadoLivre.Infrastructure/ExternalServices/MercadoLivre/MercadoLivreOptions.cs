namespace Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre;

public sealed class MercadoLivreOptions
{
    public const string SectionName = "MercadoLivre";
    public const string StoreName = "mercadolivre";

    public string ApiBaseUrl { get; init; } = "https://api.mercadolibre.com/";
    /// <summary>Where the user authorizes the app (authorization code flow).</summary>
    public string AuthBaseUrl { get; init; } = "https://auth.mercadolivre.com.br/";
    public string SiteId { get; init; } = "MLB";

    /// <summary>App credentials from the developer portal. Secrets: set via environment / .env, never in appsettings.</summary>
    public string ClientId { get; init; } = "";
    public string ClientSecret { get; init; } = "";
    /// <summary>Redirect URI registered in the app (must match exactly).</summary>
    public string RedirectUri { get; init; } = "";
    /// <summary>Optional bootstrap refresh token, used only while no token is stored in the database.</summary>
    public string RefreshToken { get; init; } = "";

    public int TimeoutSeconds { get; init; } = 30;
    /// <summary>Catalog products read per search term.</summary>
    public int ResultsPerTerm { get; init; } = 20;
    /// <summary>Pause between requests, to stay well under the rate limit.</summary>
    public int DelayBetweenRequestsMs { get; init; } = 300;
    /// <summary>Refresh the access token when it expires within this margin.</summary>
    public int TokenRefreshMarginMinutes { get; init; } = 10;

    public bool HasCredentials => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
