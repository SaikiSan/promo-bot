using Microsoft.EntityFrameworkCore;
using Promo.Publisher.WhatsApp.Domain.Deliveries;
using Promo.Publisher.WhatsApp.Infrastructure.Data.Repositories._Share;

namespace Promo.Publisher.WhatsApp.Infrastructure.Data.Repositories;

internal sealed class DeliveryRepository(PublisherDbContext context) : BaseRepository<Delivery>(context), IDeliveryRepository
{
    public Task<int> CountSuccessfulSinceAsync(DateTimeOffset since, CancellationToken cancellationToken)
        => _dbSet.CountAsync(d => d.Error == null && d.SentAt >= since, cancellationToken);

    public Task<DateTimeOffset?> GetLastAttemptAtAsync(CancellationToken cancellationToken)
        => _dbSet.MaxAsync(d => (DateTimeOffset?)d.SentAt, cancellationToken);
}
