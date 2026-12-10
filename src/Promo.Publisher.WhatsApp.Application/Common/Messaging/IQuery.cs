namespace Promo.Publisher.WhatsApp.Application.Common.Messaging;

public interface IQuery<TResponse> : IRequest<Result<TResponse>>;
