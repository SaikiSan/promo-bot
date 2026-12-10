namespace Promo.Collector.MercadoLivre.Api.Infrastructure;

/// <summary>
/// CORS for the external OAuth callback page: it runs on the redirect URI's origin (https) and posts the
/// code to this API on localhost.
/// </summary>
public static class OAuthCallbackCors
{
    public const string PolicyName = "OAuthCallback";

    /// <summary>Origin ("scheme://host[:port]") of the redirect URI, or null when it is empty or invalid.</summary>
    public static string? OriginOf(string? redirectUri)
        => Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : null;

    /// <summary>
    /// Chrome asks the server before a public https page calls localhost (Private Network Access):
    /// the preflight carries Access-Control-Request-Private-Network and expects the matching Allow header.
    /// </summary>
    public static IApplicationBuilder UsePrivateNetworkAccess(this IApplicationBuilder app)
        => app.Use(async (context, next) =>
        {
            if (HttpMethods.IsOptions(context.Request.Method)
                && context.Request.Headers.ContainsKey("Access-Control-Request-Private-Network"))
            {
                context.Response.Headers["Access-Control-Allow-Private-Network"] = "true";
            }

            await next(context);
        });
}
