using Microsoft.OpenApi.Models;
using Scalar.AspNetCore;

namespace Promo.Collector.MercadoLivre.Api.Infrastructure;

public static class ScalarConfiguration
{
    private const string Title = "Promo - Collector Mercado Livre";

    public static void AddScalar(this IHostApplicationBuilder builder)
    {
        builder.Services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info = new OpenApiInfo
                {
                    Title = Title,
                    Version = "v1",
                    Description = "Coleta preços no Mercado Livre, detecta promoções e gerencia os links de afiliado pendentes."
                };
                return Task.CompletedTask;
            });
        });
    }

    public static void AddScalarConfigured(this WebApplication app)
    {
        app.MapOpenApi();

        app.MapScalarApiReference(options => options.WithTitle(Title));

        app.MapGet("/", () => Results.Redirect("/scalar/v1"))
           .ExcludeFromDescription();
    }
}
