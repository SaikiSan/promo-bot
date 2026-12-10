using Microsoft.EntityFrameworkCore;
using Promo.Publisher.WhatsApp.Domain.Candidates;
using Promo.Publisher.WhatsApp.Domain.Deliveries;
using Promo.Publisher.WhatsApp.Infrastructure.Data.Repositories._Share;

namespace Promo.Publisher.WhatsApp.Infrastructure.Data.Repositories;

internal sealed class CandidateRepository(PublisherDbContext context) : BaseRepository<Candidate>(context), ICandidateRepository
{
    public Task<Candidate?> GetByStoreAndPromotionAsync(string store, long promotionId, CancellationToken cancellationToken)
        => _dbSet.FirstOrDefaultAsync(c => c.Store == store && c.PromotionId == promotionId, cancellationToken);

    public Task<Candidate?> GetNextToSendAsync(DateTimeOffset now, DateTimeOffset productSentSince, int maxAttempts, CancellationToken cancellationToken)
    {
        var deliveries = _context.Set<Delivery>();

        return _dbSet
            .Where(c => c.ExpiresAt > now)
            .Where(c => !deliveries.Any(d => d.CandidateId == c.Id && d.Error == null))
            .Where(c => deliveries.Count(d => d.CandidateId == c.Id && d.Error != null) < maxAttempts)
            .Where(c => !_dbSet.Any(other =>
                other.Store == c.Store &&
                other.ProductExternalId == c.ProductExternalId &&
                deliveries.Any(d => d.CandidateId == other.Id && d.Error == null && d.SentAt >= productSentSince)))
            .OrderByDescending(c => c.Score)
            .ThenBy(c => c.ReceivedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
