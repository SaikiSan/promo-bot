namespace Promo.Collectors.Core.Domain.Products;

public interface IPriceHistoryRepository
{
    Task<PriceSnapshot?> GetLastAsync(long productId, CancellationToken cancellationToken);

    /// <summary>
    /// Snapshots collected since <paramref name="since"/> plus the last one before it
    /// (the price in effect when the window opens), ordered by CollectedAt.
    /// </summary>
    Task<List<PriceSnapshot>> GetSinceAsync(long productId, DateTimeOffset since, CancellationToken cancellationToken);

    void Add(PriceSnapshot snapshot);
}
