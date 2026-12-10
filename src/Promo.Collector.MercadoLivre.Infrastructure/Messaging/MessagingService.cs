using MassTransit;

namespace Promo.Collector.MercadoLivre.Infrastructure.Messaging;

internal sealed class MessagingService(IPublishEndpoint publishEndpoint) : IMessagingService
{
    public Task PublishMessageAsync<T>(T message, CancellationToken cancellationToken) where T : class
        => publishEndpoint.Publish(message, cancellationToken);
}
