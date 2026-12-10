namespace Promo.Collectors.Core.Application.DTOs.Collections;

public record CollectionSummaryDTO
{
    public string Category { get; init; } = "";
    public int Terms { get; init; }
    public int FailedTerms { get; init; }
    public int Listings { get; init; }
    public int Filtered { get; init; }
    public int NewProducts { get; init; }
    public int PriceChanges { get; init; }
    public int PromotionsCreated { get; init; }
    public int NotADeal { get; init; }
    public int Duplicates { get; init; }
    public int Errors { get; init; }
}
