using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data;

/// <summary>Used only by `dotnet ef` (migrations). No database connection is opened to add a migration.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MercadoLivreDbContext>
{
    public MercadoLivreDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__PromoDb")
            ?? "Host=localhost;Port=5432;Database=promo;Username=promo;Password=promo";

        var options = new DbContextOptionsBuilder<MercadoLivreDbContext>();
        DbContextSetup.Configure(options, DbContextSetup.BuildDataSource(connectionString));
        return new MercadoLivreDbContext(options.Options);
    }
}
