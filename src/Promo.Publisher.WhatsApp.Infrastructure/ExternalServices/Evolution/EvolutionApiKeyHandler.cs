using Microsoft.Extensions.Options;

namespace Promo.Publisher.WhatsApp.Infrastructure.ExternalServices.Evolution;

internal sealed class EvolutionApiKeyHandler(IOptions<EvolutionOptions> options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove("apikey");
        request.Headers.TryAddWithoutValidation("apikey", options.Value.ApiKey);
        return base.SendAsync(request, cancellationToken);
    }
}
