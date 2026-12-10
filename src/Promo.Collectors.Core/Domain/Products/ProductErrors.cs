namespace Promo.Collectors.Core.Domain.Products;

public static class ProductErrors
{
    public static readonly Error NotFound = new(
        "Product.NotFound",
        "The product with the specified identifier was not found");

    public static readonly Error InvalidExternalId = new(
        "Product.InvalidExternalId",
        $"The product external id is required and must have at most {Product.ExternalIdMaxLength} characters");

    public static readonly Error InvalidName = new(
        "Product.InvalidName",
        "The product name cannot be empty");

    public static readonly Error InvalidUrl = new(
        "Product.InvalidUrl",
        "The product url cannot be empty");
}
