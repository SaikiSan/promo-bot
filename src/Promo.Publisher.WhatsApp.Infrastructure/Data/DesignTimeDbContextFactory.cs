using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Promo.Publisher.WhatsApp.Infrastructure.Data;

/// <summary>Used only by `dotnet ef` (migrations). No database connection is opened to add a migration.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<PublisherDbContext>
{
    public PublisherDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__PromoDb")
            ?? "Host=localhost;Port=5432;Database=promo;Username=promo;Password=promo";

        var options = new DbContextOptionsBuilder<PublisherDbContext>();
        DbContextSetup.Configure(options, DbContextSetup.BuildDataSource(connectionString));
        return new PublisherDbContext(options.Options);
    }
}
