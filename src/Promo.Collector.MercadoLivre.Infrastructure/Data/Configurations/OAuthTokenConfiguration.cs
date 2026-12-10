using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Promo.Collector.MercadoLivre.Infrastructure.ExternalServices.MercadoLivre.Auth;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Configurations;

public class OAuthTokenConfiguration : IEntityTypeConfiguration<OAuthToken>
{
    public void Configure(EntityTypeBuilder<OAuthToken> builder)
    {
        builder.ToTable("oauth_tokens");
        builder.HasKey(z => z.Id);
        builder.Property(z => z.Id).ValueGeneratedNever();
        builder.Property(z => z.AccessToken);
        builder.Property(z => z.RefreshToken);
        builder.Property(z => z.ExpiresAt);
        builder.Property(z => z.UserId);
        builder.Property(z => z.UpdatedAt);
    }
}
