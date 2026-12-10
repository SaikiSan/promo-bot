namespace Promo.Collector.MercadoLivre.Api.Extensions;

public static class ResultExtensions
{
    public static IHttpResult ToApiResult<T>(this Result<T> result, string? successMessage = null)
    {
        var response = ApiResponse<T>.FromResult(result, successMessage);

        return Results.Json(response,
            statusCode: result.Status switch
            {
                ResultStatus.Ok => StatusCodes.Status200OK,
                ResultStatus.Created => StatusCodes.Status201Created,
                ResultStatus.Invalid => StatusCodes.Status422UnprocessableEntity,
                ResultStatus.NotFound => StatusCodes.Status404NotFound,
                ResultStatus.Unavailable => StatusCodes.Status503ServiceUnavailable,
                _ => StatusCodes.Status400BadRequest
            });
    }
}
