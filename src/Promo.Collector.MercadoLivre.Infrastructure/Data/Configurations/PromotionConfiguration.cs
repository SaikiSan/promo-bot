using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Promo.Collectors.Core.Domain.Products;
using Promo.Collectors.Core.Domain.Promotions;
using Promo.Collector.MercadoLivre.Infrastructure.Data.Converters;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Configurations;

public class PromotionConfiguration : IEntityTypeConfiguration<Promotion>
{
    public void Configure(EntityTypeBuilder<Promotion> builder)
    {
        builder.ToTable("promotions", t =>
            t.HasCheckConstraint("ck_promotions_original_value_positive", "original_value > 0"));

        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).UseIdentityByDefaultColumn();

        builder.Property(z => z.OriginalValue).HasPrecision(10, 2);
        builder.Property(z => z.FinalValue).HasPrecision(10, 2);
        builder.Property(z => z.PixValue).HasPrecision(10, 2);

        builder.Property(z => z.DiscountPct)
               .HasPrecision(5, 2)
               .HasComputedColumnSql("ROUND(100 * (1 - final_value / original_value), 2)", stored: true);

        builder.Property(z => z.DiscountTypes)
               .HasColumnType($"{MercadoLivreDbContext.Schema}.{DbContextSetup.DiscountTypeEnumName}[]");

        builder.Property(z => z.CouponCode).HasMaxLength(Promotion.CouponCodeMaxLength);
        builder.Property(z => z.EventName).HasMaxLength(Promotion.EventNameMaxLength);
        builder.Property(z => z.InterestFreeInstallments);
        builder.Property(z => z.AffiliateLink);
        builder.Property(z => z.Message);
        builder.Property(z => z.Score).HasPrecision(6, 2);

        builder.Property(z => z.Status)
               .HasConversion<PromotionStatusConverter>()
               .HasMaxLength(20)
               .HasDefaultValueSql($"'{PromotionStatusConverter.AwaitingLink}'")
               // The DB default only covers raw inserts; EF always sends the status (no value equals this sentinel).
               .HasSentinel((PromotionStatus)(-1));

        builder.Property(z => z.CreatedAt).HasDefaultValueSql("now()");
        builder.Property(z => z.ExpiresAt);

        builder.HasIndex(z => z.Status);
        builder.HasIndex(z => new { z.ProductId, z.CreatedAt })
               .IsDescending(false, true)
               .HasDatabaseName("ix_promotions_product_id_created_at_desc");

        builder.HasOne<Product>()
               .WithMany()
               .HasForeignKey(z => z.ProductId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
