using Promo.Collectors.Core.Application.DTOs.Collections;

namespace Promo.Collectors.Core.Application.Features.Collections.Commands;

/// <summary>
/// One collection cycle of a category: for each search term, reads the store, records price changes,
/// evaluates every listing and creates promotions (awaiting the affiliate link).
/// </summary>
public record CollectCategoryCommand(string Category) : IRequest<Result<CollectionSummaryDTO>>;
