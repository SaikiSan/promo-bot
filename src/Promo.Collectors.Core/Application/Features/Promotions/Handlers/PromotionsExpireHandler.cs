using Promo.Collectors.Core.Application.Features.Promotions.Commands;

namespace Promo.Collectors.Core.Application.Features.Promotions.Handlers;

internal sealed class PromotionsExpireHandler(IPromotionRepository promotionRepository, TimeProvider timeProvider)
    : IRequestHandler<PromotionsExpireCommand, Result<int>>
{
    public async Task<Result<int>> Handle(PromotionsExpireCommand request, CancellationToken cancellationToken)
        => Result.Success(await promotionRepository.ExpireOverdueAsync(timeProvider.GetUtcNow(), cancellationToken));
}
