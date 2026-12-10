namespace Promo.Collectors.Core.Application.Common.Interfaces;

public interface IMessagingService
{
    Task PublishMessageAsync<T>(T message, CancellationToken cancellationToken) where T : class;
}
