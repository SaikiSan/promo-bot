using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Promo.Collector.MercadoLivre.Api.Infrastructure;

public class CustomExceptionHandler(IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var problemDetails = exception switch
        {
            BadHttpRequestException ex => Problem(httpContext, StatusCodes.Status400BadRequest, "Bad request", ex.Message),
            _ => Problem(httpContext, StatusCodes.Status500InternalServerError, "Internal server error", exception.Message),
        };

        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            Exception = exception,
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        });
    }

    private static ProblemDetails Problem(HttpContext httpContext, int status, string title, string detail)
    {
        httpContext.Response.StatusCode = status;

        return new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail
        };
    }
}
