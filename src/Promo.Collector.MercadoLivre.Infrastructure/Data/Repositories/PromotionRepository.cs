using Microsoft.EntityFrameworkCore;
using Promo.Collector.MercadoLivre.Infrastructure.Data.Repositories._Share;
using Promo.Collectors.Core.Domain.Promotions;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Repositories;

internal sealed class PromotionRepository(MercadoLivreDbContext context) : BaseRepository<Promotion>(context), IPromotionRepository
{
    public Task<Promotion?> GetLastForProductAsync(long productId, CancellationToken cancellationToken)
        => _dbSet
            .AsNoTracking()
            .Where(p => p.ProductId == productId)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> ExpireOverdueAsync(DateTimeOffset now, CancellationToken cancellationToken)
        => _dbSet
            .Where(p => p.Status == PromotionStatus.AwaitingLink && p.ExpiresAt <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PromotionStatus.Expired), cancellationToken);
}
