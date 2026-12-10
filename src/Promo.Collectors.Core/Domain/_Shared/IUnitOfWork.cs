namespace Promo.Collectors.Core.Domain._Shared;

public interface IUnitOfWork
{
    Task BeginTransactionAsync(CancellationToken cancellationToken = default);
    Task CommitAsync(CancellationToken cancellationToken = default);
    Task RollbackAsync(CancellationToken cancellationToken = default);
    /// <summary>Discards tracked, uncommitted changes (used to isolate a failed item in a batch).</summary>
    void DiscardChanges();
}
