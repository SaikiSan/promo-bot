namespace Promo.Collector.MercadoLivre.Api.Services;

public class ApiResponse<T>
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public T? Data { get; set; }
    public Dictionary<string, string[]>? Errors { get; set; }

    public static ApiResponse<T> FromResult(Result<T> result, string? successMessage = null)
    {
        if (result.IsSuccess)
        {
            return new ApiResponse<T>
            {
                Success = true,
                Message = successMessage ?? "Operation completed successfully.",
                Data = result.Value
            };
        }

        if (result.Status == ResultStatus.Invalid && result.ValidationErrors.Any())
        {
            return new ApiResponse<T>
            {
                Success = false,
                Message = "Validation failed.",
                Errors = result.ValidationErrors
                    .GroupBy(e => e.Identifier)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())
            };
        }

        return new ApiResponse<T>
        {
            Success = false,
            Message = string.Join("; ", result.Errors)
        };
    }
}
