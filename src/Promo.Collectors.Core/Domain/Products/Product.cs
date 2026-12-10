namespace Promo.Collectors.Core.Domain.Products;

/// <summary>A product tracked by a collector, identified by the store's own id (e.g. MLB123456789).</summary>
public class Product : BaseEntity
{
    public const int ExternalIdMaxLength = 50;
    public const int NameMaxLength = 300;
    public const int CategoryMaxLength = 100;

    public required string ExternalId { get; set; }
    public required string Name { get; set; }
    public required string Url { get; set; }
    public string? ImageUrl { get; set; }
    public string? Category { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public static Result<Product> Create(
        string externalId,
        string name,
        string url,
        string? imageUrl,
        string? category,
        DateTimeOffset createdAt)
    {
        var errors = new List<ValidationError>();

        if (string.IsNullOrWhiteSpace(externalId) || externalId.Length > ExternalIdMaxLength)
            errors.Add(ProductErrors.InvalidExternalId.ToValidationError());
        if (string.IsNullOrWhiteSpace(name))
            errors.Add(ProductErrors.InvalidName.ToValidationError());
        if (string.IsNullOrWhiteSpace(url))
            errors.Add(ProductErrors.InvalidUrl.ToValidationError());

        if (errors.Count != 0)
            return Result.Invalid(errors);

        return Result.Success(new Product
        {
            ExternalId = externalId.Trim(),
            Name = Truncate(name.Trim(), NameMaxLength),
            Url = url.Trim(),
            ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? null : imageUrl.Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? null : Truncate(category.Trim(), CategoryMaxLength),
            CreatedAt = createdAt
        });
    }

    /// <summary>Keeps name, url and image in sync with the store. Returns true when something changed.</summary>
    public bool UpdateDetails(string name, string url, string? imageUrl)
    {
        var newName = string.IsNullOrWhiteSpace(name) ? Name : Truncate(name.Trim(), NameMaxLength);
        var newUrl = string.IsNullOrWhiteSpace(url) ? Url : url.Trim();
        var newImage = string.IsNullOrWhiteSpace(imageUrl) ? ImageUrl : imageUrl.Trim();

        if (newName == Name && newUrl == Url && newImage == ImageUrl)
            return false;

        Name = newName;
        Url = newUrl;
        ImageUrl = newImage;
        return true;
    }

    private static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];
}
