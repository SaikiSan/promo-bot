using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Promo.Collector.MercadoLivre.Infrastructure.Data;

namespace Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;

/// <summary>
/// OAuth 2.0 authorization code flow of Mercado Livre. Singleton: keeps the access token in memory and
/// serializes refreshes (refresh tokens are single-use, two concurrent refreshes would invalidate each other).
/// </summary>
internal sealed class MercadoLivreAuthService(
    IHttpClientFactory httpClientFactory,
    IServiceScopeFactory scopeFactory,
    IOptions<MercadoLivreOptions> options,
    TimeProvider timeProvider,
    ILogger<MercadoLivreAuthService> logger) : IMercadoLivreAuthService
{
    public const string HttpClientName = "MercadoLivreAuth";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private OAuthToken? _cached;

    private MercadoLivreOptions Settings => options.Value;

    public Result<string> GetAuthorizationUrl()
    {
        if (!Settings.HasCredentials || string.IsNullOrWhiteSpace(Settings.RedirectUri))
            return Result.Unavailable("MercadoLivre:ClientId, ClientSecret and RedirectUri must be configured.");

        var url = $"{Settings.AuthBaseUrl.TrimEnd('/')}/authorization?response_type=code" +
                  $"&client_id={Uri.EscapeDataString(Settings.ClientId)}" +
                  $"&redirect_uri={Uri.EscapeDataString(Settings.RedirectUri)}";
        return Result.Success(url);
    }

    public async Task<Result<MercadoLivreAuthStatus>> ExchangeCodeAsync(string code, CancellationToken cancellationToken)
    {
        if (!Settings.HasCredentials || string.IsNullOrWhiteSpace(Settings.RedirectUri))
            return Result.Unavailable("MercadoLivre:ClientId, ClientSecret and RedirectUri must be configured.");
        if (string.IsNullOrWhiteSpace(code))
            return Result.Invalid(new ValidationError("code", "The authorization code is required."));

        await _lock.WaitAsync(cancellationToken);
        try
        {
            var response = await RequestTokenAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["client_id"] = Settings.ClientId,
                ["client_secret"] = Settings.ClientSecret,
                ["code"] = code.Trim(),
                ["redirect_uri"] = Settings.RedirectUri
            }, cancellationToken);

            if (!response.IsSuccess)
                return Result.Invalid(new ValidationError("code", string.Join("; ", response.Errors)));

            var token = await SaveAsync(response.Value, cancellationToken);
            logger.LogInformation("Mercado Livre autorizado para o usuário {UserId}", token.UserId);
            return Result.Success(ToStatus(token));
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<string?> GetAccessTokenAsync(bool forceRefresh, CancellationToken cancellationToken)
    {
        if (!forceRefresh && IsFresh(_cached))
            return _cached!.AccessToken;

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (!forceRefresh && IsFresh(_cached))
                return _cached!.AccessToken;

            var stored = await LoadAsync(cancellationToken);
            if (!forceRefresh && IsFresh(stored))
            {
                _cached = stored;
                return stored!.AccessToken;
            }

            var refreshToken = stored?.RefreshToken ?? Settings.RefreshToken;
            if (string.IsNullOrWhiteSpace(refreshToken) || !Settings.HasCredentials)
                return null;

            var response = await RequestTokenAsync(new Dictionary<string, string>
            {
                ["grant_type"] = "refresh_token",
                ["client_id"] = Settings.ClientId,
                ["client_secret"] = Settings.ClientSecret,
                ["refresh_token"] = refreshToken
            }, cancellationToken);

            if (!response.IsSuccess)
            {
                logger.LogError("Falha ao renovar o token do Mercado Livre: {Errors}. Autorize novamente em /auth/mercadolivre/login",
                    string.Join("; ", response.Errors));
                _cached = null;
                return null;
            }

            _cached = await SaveAsync(response.Value, cancellationToken);
            logger.LogInformation("Token do Mercado Livre renovado (expira em {ExpiresAt})", _cached.ExpiresAt);
            return _cached.AccessToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<MercadoLivreAuthStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        var token = _cached ?? await LoadAsync(cancellationToken);
        return token is null
            ? new MercadoLivreAuthStatus(Settings.HasCredentials, false, null, null)
            : ToStatus(token);
    }

    private MercadoLivreAuthStatus ToStatus(OAuthToken token)
        => new(Settings.HasCredentials, true, token.ExpiresAt, token.UserId);

    private bool IsFresh(OAuthToken? token)
        => token is not null
           && token.ExpiresAt - TimeSpan.FromMinutes(Settings.TokenRefreshMarginMinutes) > timeProvider.GetUtcNow();

    private async Task<Result<TokenResponse>> RequestTokenAsync(Dictionary<string, string> form, CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient(HttpClientName);
        try
        {
            using var response = await client.PostAsync("oauth/token", new FormUrlEncodedContent(form), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return Result.Error($"Mercado Livre returned {(int)response.StatusCode} on oauth/token: {Truncate(body)}");
            }

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
            return token is { AccessToken.Length: > 0, RefreshToken.Length: > 0 }
                ? Result.Success(token)
                : Result.Error("Mercado Livre returned a token response without access_token/refresh_token.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return Result.Error($"Could not reach Mercado Livre oauth/token: {ex.Message}");
        }
    }

    private async Task<OAuthToken?> LoadAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MercadoLivreDbContext>();
        return await context.OAuthTokens.AsNoTracking().FirstOrDefaultAsync(t => t.Id == OAuthToken.SingletonId, cancellationToken);
    }

    private async Task<OAuthToken> SaveAsync(TokenResponse response, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<MercadoLivreDbContext>();

        var now = timeProvider.GetUtcNow();
        var token = await context.OAuthTokens.FirstOrDefaultAsync(t => t.Id == OAuthToken.SingletonId, cancellationToken);
        if (token is null)
        {
            token = new OAuthToken { Id = OAuthToken.SingletonId, AccessToken = "", RefreshToken = "" };
            context.OAuthTokens.Add(token);
        }

        token.AccessToken = response.AccessToken;
        token.RefreshToken = response.RefreshToken;
        token.ExpiresAt = now.AddSeconds(response.ExpiresIn > 0 ? response.ExpiresIn : 21600);
        token.UserId = response.UserId ?? token.UserId;
        token.UpdatedAt = now;

        await context.SaveChangesAsync(cancellationToken);
        return token;
    }

    private static string Truncate(string value) => value.Length <= 300 ? value : value[..300];

    internal sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string RefreshToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn,
        [property: JsonPropertyName("user_id")] long? UserId);
}
