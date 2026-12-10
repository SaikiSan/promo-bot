namespace Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;

public sealed record MercadoLivreAuthStatus(bool HasCredentials, bool IsAuthenticated, DateTimeOffset? AccessTokenExpiresAt, long? UserId);

public interface IMercadoLivreAuthService
{
    /// <summary>URL where the user authorizes the app; Mercado Livre redirects back to RedirectUri with ?code=.</summary>
    Result<string> GetAuthorizationUrl();

    /// <summary>Exchanges the authorization code for tokens and stores them.</summary>
    Task<Result<MercadoLivreAuthStatus>> ExchangeCodeAsync(string code, CancellationToken cancellationToken);

    /// <summary>Valid access token (refreshing it when needed), or null when the app is not authorized yet.</summary>
    Task<string?> GetAccessTokenAsync(bool forceRefresh, CancellationToken cancellationToken);

    Task<MercadoLivreAuthStatus> GetStatusAsync(CancellationToken cancellationToken);
}
