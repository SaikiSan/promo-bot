using Microsoft.EntityFrameworkCore;
using Promo.Collectors.Core.Domain.Products;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Repositories;

internal sealed class PriceHistoryRepository(MercadoLivreDbContext context) : IPriceHistoryRepository
{
    public Task<PriceSnapshot?> GetLastAsync(long productId, CancellationToken cancellationToken)
        => context.PriceHistory
            .AsNoTracking()
            .Where(p => p.ProductId == productId)
            .OrderByDescending(p => p.CollectedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<List<PriceSnapshot>> GetSinceAsync(long productId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        var inWindow = await context.PriceHistory
            .AsNoTracking()
            .Where(p => p.ProductId == productId && p.CollectedAt >= since)
            .OrderBy(p => p.CollectedAt)
            .ToListAsync(cancellationToken);

        var beforeWindow = await context.PriceHistory
            .AsNoTracking()
            .Where(p => p.ProductId == productId && p.CollectedAt < since)
            .OrderByDescending(p => p.CollectedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (beforeWindow is not null)
            inWindow.Insert(0, beforeWindow);

        return inWindow;
    }

    public void Add(PriceSnapshot snapshot) => context.PriceHistory.Add(snapshot);
}
