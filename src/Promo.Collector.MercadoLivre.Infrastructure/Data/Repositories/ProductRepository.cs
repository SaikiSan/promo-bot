using Microsoft.EntityFrameworkCore;
using Promo.Collector.MercadoLivre.Infrastructure.Data.Repositories._Share;
using Promo.Collectors.Core.Domain.Products;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Repositories;

internal sealed class ProductRepository(MercadoLivreDbContext context) : BaseRepository<Product>(context), IProductRepository
{
    public Task<Product?> GetByExternalIdAsync(string externalId, CancellationToken cancellationToken)
        => _dbSet.FirstOrDefaultAsync(p => p.ExternalId == externalId, cancellationToken);
}
