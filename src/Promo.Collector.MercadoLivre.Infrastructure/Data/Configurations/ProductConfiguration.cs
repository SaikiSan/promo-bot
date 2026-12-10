using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Promo.Collectors.Core.Domain.Products;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products");

        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).UseIdentityByDefaultColumn();

        builder.Property(z => z.ExternalId).HasMaxLength(Product.ExternalIdMaxLength);
        builder.HasIndex(z => z.ExternalId).IsUnique();

        builder.Property(z => z.Name).HasMaxLength(Product.NameMaxLength);
        builder.Property(z => z.Url);
        builder.Property(z => z.ImageUrl);
        builder.Property(z => z.Category).HasMaxLength(Product.CategoryMaxLength);
        builder.Property(z => z.CreatedAt).HasDefaultValueSql("now()");
    }
}
