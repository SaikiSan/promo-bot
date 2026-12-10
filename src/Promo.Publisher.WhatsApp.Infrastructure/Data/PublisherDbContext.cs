using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Promo.Publisher.WhatsApp.Domain.Candidates;
using Promo.Publisher.WhatsApp.Domain.Deliveries;

namespace Promo.Publisher.WhatsApp.Infrastructure.Data;

public class PublisherDbContext(DbContextOptions<PublisherDbContext> options) : DbContext(options)
{
    public const string Schema = "publisher";

    public DbSet<Candidate> Candidates { get; set; }
    public DbSet<Delivery> Deliveries { get; set; }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
