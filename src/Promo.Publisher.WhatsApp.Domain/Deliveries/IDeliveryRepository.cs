namespace Promo.Publisher.WhatsApp.Domain.Deliveries;

public interface IDeliveryRepository : IBaseRepository<Delivery>
{
    Task<int> CountSuccessfulSinceAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>When the last send attempt (successful or not) happened, to keep the interval across restarts.</summary>
    Task<DateTimeOffset?> GetLastAttemptAtAsync(CancellationToken cancellationToken);
}
