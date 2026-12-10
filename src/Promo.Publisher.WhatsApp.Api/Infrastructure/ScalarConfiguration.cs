using Microsoft.OpenApi.Models;
using Scalar.AspNetCore;

namespace Promo.Publisher.WhatsApp.Api.Infrastructure;

public static class ScalarConfiguration
{
    private const string Title = "Promo - Publisher WhatsApp";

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
                    Description = "Recebe promoções dos coletores, escolhe a melhor e envia ao grupo de WhatsApp pela Evolution API."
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
