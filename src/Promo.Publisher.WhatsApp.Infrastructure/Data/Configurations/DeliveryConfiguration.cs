using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Promo.Publisher.WhatsApp.Domain.Candidates;
using Promo.Publisher.WhatsApp.Domain.Deliveries;

namespace Promo.Publisher.WhatsApp.Infrastructure.Data.Configurations;

public class DeliveryConfiguration : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> builder)
    {
        builder.ToTable("deliveries");

        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).UseIdentityByDefaultColumn();

        builder.Property(z => z.Channel)
               .HasMaxLength(Delivery.ChannelMaxLength)
               .HasDefaultValueSql($"'{Delivery.WhatsAppChannel}'");
        builder.Property(z => z.SentAt).HasDefaultValueSql("now()");
        builder.Property(z => z.MessageId).HasMaxLength(Delivery.MessageIdMaxLength);
        builder.Property(z => z.Error);

        builder.Ignore(z => z.Succeeded);

        builder.HasIndex(z => new { z.CandidateId, z.SentAt });
        builder.HasIndex(z => z.SentAt);

        builder.HasOne<Candidate>()
               .WithMany()
               .HasForeignKey(z => z.CandidateId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
