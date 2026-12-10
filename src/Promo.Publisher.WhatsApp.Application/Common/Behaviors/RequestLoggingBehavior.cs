using Microsoft.Extensions.Logging;

namespace Promo.Publisher.WhatsApp.Application.Common.Behaviors;

public class RequestLoggingBehavior<TRequest, TResponse>(ILogger<RequestLoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IBaseCommand
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        logger.LogInformation("Processando command {Name}", typeof(TRequest).Name);
        return await next();
    }
}
