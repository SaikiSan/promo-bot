namespace Promo.Collectors.Core.Domain.Products;

public interface IProductRepository : IBaseRepository<Product>
{
    Task<Product?> GetByExternalIdAsync(string externalId, CancellationToken cancellationToken);
}
