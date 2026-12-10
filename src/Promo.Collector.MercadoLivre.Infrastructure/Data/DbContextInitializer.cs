using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data;

public static class InitializerExtensions
{
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var initializer = scope.ServiceProvider.GetRequiredService<DbContextInitializer>();
        await initializer.InitializeAsync();
    }
}

public class DbContextInitializer(ILogger<DbContextInitializer> logger, MercadoLivreDbContext context)
{
    public async Task InitializeAsync()
    {
        try
        {
            await context.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao aplicar as migrations do schema {Schema}", MercadoLivreDbContext.Schema);
            throw;
        }
    }
}
