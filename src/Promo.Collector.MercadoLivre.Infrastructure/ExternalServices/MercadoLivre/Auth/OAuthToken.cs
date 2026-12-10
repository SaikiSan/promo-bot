namespace Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;

/// <summary>
/// OAuth tokens of the Mercado Livre app (single row). Stored because refresh tokens are single-use:
/// every refresh returns a new one that must replace the previous.
/// </summary>
public class OAuthToken : BaseEntity
{
    public const long SingletonId = 1;

    public required string AccessToken { get; set; }
    public required string RefreshToken { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public long? UserId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
