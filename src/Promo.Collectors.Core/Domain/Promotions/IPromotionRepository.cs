namespace Promo.Collectors.Core.Domain.Promotions;

public interface IPromotionRepository : IBaseRepository<Promotion>
{
    Task<Promotion?> GetLastForProductAsync(long productId, CancellationToken cancellationToken);

    /// <summary>Marks promotions still awaiting a link whose expiration has passed as expired. Returns how many.</summary>
    Task<int> ExpireOverdueAsync(DateTimeOffset now, CancellationToken cancellationToken);
}
