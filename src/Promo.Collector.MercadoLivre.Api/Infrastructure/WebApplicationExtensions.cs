using Promo.Collector.MercadoLivre.Api.Endpoints;

namespace Promo.Collector.MercadoLivre.Api.Infrastructure;

public static class WebApplicationExtensions
{
    public static WebApplication MapEndpoints(this WebApplication app)
    {
        app.PromotionMapEndpoints();
        app.CollectionMapEndpoints();
        app.MercadoLivreAuthMapEndpoints();

        return app;
    }
}
