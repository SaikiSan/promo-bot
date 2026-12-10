using Microsoft.Extensions.Logging;
using Promo.Collectors.Core.Application.Features.Promotions.Commands;
using Promo.Collectors.Core.Domain.Promotions.Messages;
using Promo.Contracts.Promotions;

namespace Promo.Collectors.Core.Application.Features.Promotions.Handlers;

internal sealed class PromotionSetAffiliateLinkHandler(
    IValidator<PromotionSetAffiliateLinkCommand> validator,
    IPromotionRepository promotionRepository,
    IProductRepository productRepository,
    IStoreClient storeClient,
    IMessagingService messagingService,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<PromotionSetAffiliateLinkHandler> logger)
    : BaseHandler<PromotionSetAffiliateLinkCommand>(validator)
{
    protected override async Task<Result<long>> ExecuteAsync(PromotionSetAffiliateLinkCommand command, CancellationToken cancellationToken)
    {
        var promotion = await promotionRepository.GetEntityAsync(command.PromotionId, cancellationToken);
        if (promotion is null)
            return Result.NotFound(PromotionErrors.NotFound.Name);

        if (promotion.Status == PromotionStatus.AwaitingLink && promotion.IsExpired(timeProvider.GetUtcNow()))
        {
            promotion.Expire();
            await unitOfWork.CommitAsync(cancellationToken);
            return Result.Invalid(PromotionErrors.Expired.ToValidationError());
        }

        var link = command.AffiliateLink.Trim();
        var updated = promotion.SetAffiliateLink(link, PromotionMessageFormatter.AppendAffiliateLink(promotion.Message, link));
        if (!updated.IsSuccess)
            return Result.Invalid(updated.ValidationErrors);

        var product = await productRepository.GetEntityAsync(promotion.ProductId, cancellationToken);
        if (product is null)
            return Result.NotFound(ProductErrors.NotFound.Name);

        // Publish before committing: if the commit fails the user retries, and the publisher is idempotent
        // by (store, promotion id). The opposite order could lose the event.
        await messagingService.PublishMessageAsync(new PromotionFound(
            storeClient.StoreName,
            promotion.Id,
            product.ExternalId,
            promotion.Score,
            promotion.Message,
            product.ImageUrl,
            link,
            promotion.ExpiresAt), cancellationToken);

        await unitOfWork.CommitAsync(cancellationToken);

        logger.LogInformation("Promoção {PromotionId} ({ExternalId}) recebeu link de afiliado e foi publicada",
            promotion.Id, product.ExternalId);

        return Result.Success(promotion.Id);
    }
}
