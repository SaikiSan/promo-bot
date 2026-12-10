namespace Promo.Publisher.WhatsApp.Domain._Shared;

public interface IBaseRepository<T> where T : BaseEntity
{
    Task<T?> GetEntityAsync(long entityId, CancellationToken cancellationToken);
    void Add(T entity);
    void AddRange(IEnumerable<T> entities);
    void Update(T entity);
}
