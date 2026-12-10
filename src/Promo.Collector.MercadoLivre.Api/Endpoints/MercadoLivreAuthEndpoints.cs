using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;

namespace Promo.Collector.MercadoLivre.Api.Endpoints;

/// <summary>
/// Authorization of the Mercado Livre app (OAuth authorization code):
/// open /auth/mercadolivre/login in the browser, accept, and Mercado Livre redirects to RedirectUri?code=...
/// If RedirectUri points to /auth/mercadolivre/callback the code is exchanged automatically; otherwise copy the
/// code from the browser address bar and POST it to /auth/mercadolivre/code (docs/callback.html does it automatically).
/// </summary>
public static class MercadoLivreAuthEndpoints
{
    public record CodeRequest(string Code);

    public static void MercadoLivreAuthMapEndpoints(this IEndpointRouteBuilder app)
    {
        var route = app.MapGroup("/auth/mercadolivre")
            .WithTags("Mercado Livre authorization")
            .WithOpenApi();

        route.MapGet("login", Login)
            .Produces(StatusCodes.Status302Found)
            .Produces<ApiResponse<string>>(StatusCodes.Status503ServiceUnavailable)
            .WithSummary("Redirect to the Mercado Livre authorization page");

        route.MapGet("callback", Callback)
            .Produces<ApiResponse<MercadoLivreAuthStatus>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<MercadoLivreAuthStatus>>(StatusCodes.Status422UnprocessableEntity)
            .WithSummary("OAuth redirect target: exchanges ?code= for tokens");

        route.MapPost("code", ExchangeCode)
            .RequireCors(OAuthCallbackCors.PolicyName)
            .Produces<ApiResponse<MercadoLivreAuthStatus>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<MercadoLivreAuthStatus>>(StatusCodes.Status422UnprocessableEntity)
            .WithSummary("Exchange an authorization code copied by hand");

        route.MapGet("status", Status)
            .Produces<ApiResponse<MercadoLivreAuthStatus>>(StatusCodes.Status200OK)
            .WithSummary("Whether the app is authorized and when the access token expires");
    }

    public static IHttpResult Login(IMercadoLivreAuthService auth)
    {
        var url = auth.GetAuthorizationUrl();
        return url.IsSuccess ? Results.Redirect(url.Value) : url.ToApiResult();
    }

    public static async Task<IHttpResult> Callback(IMercadoLivreAuthService auth, string? code, CancellationToken cancellationToken)
        => (await auth.ExchangeCodeAsync(code ?? "", cancellationToken)).ToApiResult("Mercado Livre authorized.");

    public static async Task<IHttpResult> ExchangeCode(IMercadoLivreAuthService auth, CodeRequest request, CancellationToken cancellationToken)
        => (await auth.ExchangeCodeAsync(request.Code ?? "", cancellationToken)).ToApiResult("Mercado Livre authorized.");

    public static async Task<IHttpResult> Status(IMercadoLivreAuthService auth, CancellationToken cancellationToken)
        => Result.Success(await auth.GetStatusAsync(cancellationToken)).ToApiResult();
}
