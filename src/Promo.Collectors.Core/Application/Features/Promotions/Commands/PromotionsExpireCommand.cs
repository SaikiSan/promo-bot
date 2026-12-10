namespace Promo.Collectors.Core.Application.Features.Promotions.Commands;

/// <summary>Marks promotions still awaiting a link whose expiration has passed as expired. Returns how many.</summary>
public record PromotionsExpireCommand : IRequest<Result<int>>;
