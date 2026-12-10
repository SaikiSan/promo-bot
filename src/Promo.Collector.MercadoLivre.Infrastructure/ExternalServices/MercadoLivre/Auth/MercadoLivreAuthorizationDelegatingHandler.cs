using System.Net;
using System.Net.Http.Headers;

namespace Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;

/// <summary>Adds the Bearer token; on 401 forces one token refresh and retries the request once.</summary>
internal sealed class MercadoLivreAuthorizationDelegatingHandler(IMercadoLivreAuthService authService) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await authService.GetAccessTokenAsync(forceRefresh: false, cancellationToken);
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode != HttpStatusCode.Unauthorized || token is null)
            return response;

        var refreshed = await authService.GetAccessTokenAsync(forceRefresh: true, cancellationToken);
        if (refreshed is null)
            return response;

        response.Dispose();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", refreshed);
        return await base.SendAsync(request, cancellationToken);
    }
}
