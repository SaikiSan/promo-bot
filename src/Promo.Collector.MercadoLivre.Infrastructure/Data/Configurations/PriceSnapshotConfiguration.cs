using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Promo.Collectors.Core.Domain.Products;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Configurations;

public class PriceSnapshotConfiguration : IEntityTypeConfiguration<PriceSnapshot>
{
    public void Configure(EntityTypeBuilder<PriceSnapshot> builder)
    {
        builder.ToTable("price_history");

        builder.HasKey(z => new { z.ProductId, z.CollectedAt });

        builder.Property(z => z.Price).HasPrecision(10, 2);
        builder.Property(z => z.PixPrice).HasPrecision(10, 2);
        builder.Property(z => z.OriginalPrice).HasPrecision(10, 2);
        builder.Property(z => z.CollectedAt).HasDefaultValueSql("now()");

        builder.HasIndex(z => new { z.ProductId, z.CollectedAt })
               .IsDescending(false, true)
               .HasDatabaseName("ix_price_history_product_id_collected_at_desc");

        builder.HasOne<Product>()
               .WithMany()
               .HasForeignKey(z => z.ProductId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
