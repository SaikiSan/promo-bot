using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Promo.Collectors.Core.Domain.Products;
using Promo.Collectors.Core.Domain.Promotions;
using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data;

public class MercadoLivreDbContext(DbContextOptions<MercadoLivreDbContext> options) : DbContext(options)
{
    public const string Schema = "ml";

    public DbSet<Product> Products { get; set; }
    public DbSet<PriceSnapshot> PriceHistory { get; set; }
    public DbSet<Promotion> Promotions { get; set; }
    public DbSet<OAuthToken> OAuthTokens { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
