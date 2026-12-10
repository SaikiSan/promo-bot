namespace Promo.Publisher.WhatsApp.Domain._Shared;

public record Error(string Code, string Name)
{
    public static readonly Error None = new(string.Empty, string.Empty);

    public static readonly Error NullValue = new("Error.NullValue", "Null value was provided");
}

public static class ErrorExtensions
{
    public static Ardalis.Result.ValidationError ToValidationError(this Error error)
        => new() { Identifier = error.Code, ErrorCode = error.Code, ErrorMessage = error.Name };
}
