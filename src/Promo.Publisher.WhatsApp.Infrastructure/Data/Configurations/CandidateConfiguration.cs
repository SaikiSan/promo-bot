using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Promo.Publisher.WhatsApp.Domain.Candidates;

namespace Promo.Publisher.WhatsApp.Infrastructure.Data.Configurations;

public class CandidateConfiguration : IEntityTypeConfiguration<Candidate>
{
    public const string StorePromotionUniqueIndex = "ux_candidates_store_promotion_id";

    public void Configure(EntityTypeBuilder<Candidate> builder)
    {
        builder.ToTable("candidates");

        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).UseIdentityByDefaultColumn();

        builder.Property(z => z.Store).HasMaxLength(Candidate.StoreMaxLength);
        builder.Property(z => z.PromotionId);
        builder.Property(z => z.ProductExternalId).HasMaxLength(Candidate.ProductExternalIdMaxLength);
        builder.Property(z => z.Score).HasPrecision(6, 2);
        builder.Property(z => z.Message);
        builder.Property(z => z.ImageUrl);
        builder.Property(z => z.AffiliateLink);
        builder.Property(z => z.ExpiresAt);
        builder.Property(z => z.ReceivedAt).HasDefaultValueSql("now()");

        builder.HasIndex(z => new { z.Store, z.PromotionId })
               .IsUnique()
               .HasDatabaseName(StorePromotionUniqueIndex);

        builder.HasIndex(z => z.ExpiresAt);
        builder.HasIndex(z => new { z.Store, z.ProductExternalId });
    }
}
