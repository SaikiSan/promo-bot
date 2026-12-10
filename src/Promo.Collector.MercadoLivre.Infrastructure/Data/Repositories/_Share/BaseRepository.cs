using Microsoft.EntityFrameworkCore;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Repositories._Share;

internal abstract class BaseRepository<TEntity>(MercadoLivreDbContext context) : IBaseRepository<TEntity>
    where TEntity : BaseEntity
{
    protected readonly MercadoLivreDbContext _context = context;
    protected readonly DbSet<TEntity> _dbSet = context.Set<TEntity>();

    public virtual async Task<TEntity?> GetEntityAsync(long entityId, CancellationToken cancellationToken)
    {
        return await _dbSet.FirstOrDefaultAsync(z => z.Id == entityId, cancellationToken);
    }

    public void Add(TEntity entity)
    {
        _dbSet.Add(entity);
    }

    public void AddRange(IEnumerable<TEntity> entities)
    {
        _dbSet.AddRange(entities);
    }

    public void Update(TEntity entity)
    {
        _dbSet.Update(entity);
    }
}
