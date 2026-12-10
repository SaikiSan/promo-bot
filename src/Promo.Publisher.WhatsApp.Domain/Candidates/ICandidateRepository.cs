namespace Promo.Publisher.WhatsApp.Domain.Candidates;

public interface ICandidateRepository : IBaseRepository<Candidate>
{
    Task<Candidate?> GetByStoreAndPromotionAsync(string store, long promotionId, CancellationToken cancellationToken);

    /// <summary>
    /// Highest score candidate that: has not expired; was not sent yet; failed fewer than <paramref name="maxAttempts"/> times;
    /// and whose product (store + external id) had no successful delivery since <paramref name="productSentSince"/>.
    /// </summary>
    Task<Candidate?> GetNextToSendAsync(DateTimeOffset now, DateTimeOffset productSentSince, int maxAttempts, CancellationToken cancellationToken);
}
