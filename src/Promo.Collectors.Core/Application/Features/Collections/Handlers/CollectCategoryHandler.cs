using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Promo.Collectors.Core.Application.Configurations;
using Promo.Collectors.Core.Application.DTOs.Collections;
using Promo.Collectors.Core.Application.Features.Collections.Commands;
using Promo.Collectors.Core.Domain.Promotions.Detection;

namespace Promo.Collectors.Core.Application.Features.Collections.Handlers;

internal sealed class CollectCategoryHandler(
    IOptions<CollectionOptions> options,
    IStoreClient storeClient,
    IProductRepository productRepository,
    IPriceHistoryRepository priceHistoryRepository,
    IPromotionRepository promotionRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<CollectCategoryHandler> logger)
    : IRequestHandler<CollectCategoryCommand, Result<CollectionSummaryDTO>>
{
    private sealed class Counters
    {
        public int Terms, FailedTerms, Listings, Filtered, NewProducts, PriceChanges, Created, NotADeal, Duplicates, Errors;
    }

    public async Task<Result<CollectionSummaryDTO>> Handle(CollectCategoryCommand request, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var category = settings.Categories.FirstOrDefault(c =>
            string.Equals(c.Name, request.Category, StringComparison.OrdinalIgnoreCase));
        if (category is null)
            return Result.NotFound($"Category '{request.Category}' is not configured.");

        var rules = settings.RulesFor(category);
        var counters = new Counters();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var term in category.SearchTerms.Where(t => !string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            counters.Terms++;
            var search = await storeClient.SearchAsync(term, cancellationToken);
            if (!search.IsSuccess)
            {
                counters.FailedTerms++;
                logger.LogWarning("Busca '{Term}' ({Category}) falhou em {Store}: {Status} {Errors}",
                    term, category.Name, storeClient.StoreName, search.Status, string.Join("; ", search.Errors));
                continue;
            }

            foreach (var listing in search.Value.Where(l => seen.Add(l.ExternalId)))
            {
                counters.Listings++;
                try
                {
                    await ProcessListingAsync(listing, category, rules, counters, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    counters.Errors++;
                    unitOfWork.DiscardChanges();
                    logger.LogError(ex, "Erro ao processar {ExternalId} ({Category})", listing.ExternalId, category.Name);
                }
            }
        }

        var summary = new CollectionSummaryDTO
        {
            Category = category.Name,
            Terms = counters.Terms,
            FailedTerms = counters.FailedTerms,
            Listings = counters.Listings,
            Filtered = counters.Filtered,
            NewProducts = counters.NewProducts,
            PriceChanges = counters.PriceChanges,
            PromotionsCreated = counters.Created,
            NotADeal = counters.NotADeal,
            Duplicates = counters.Duplicates,
            Errors = counters.Errors
        };

        logger.LogInformation("Coleta {Category} em {Store}: {@Summary}", category.Name, storeClient.StoreName, summary);

        return counters.Terms > 0 && counters.FailedTerms == counters.Terms
            ? Result.Unavailable($"All searches of category '{category.Name}' failed.")
            : Result.Success(summary);
    }

    private async Task ProcessListingAsync(
        StoreListing listing,
        CategoryOptions category,
        PromotionRules rules,
        Counters counters,
        CancellationToken cancellationToken)
    {
        // Cheap pre-filter: blocked products are not even stored.
        if (ProductFilter.Check(listing.Title, listing.Price, rules.Filter) != FilterResult.Allowed)
        {
            counters.Filtered++;
            return;
        }

        var now = timeProvider.GetUtcNow();

        var product = await productRepository.GetByExternalIdAsync(listing.ExternalId, cancellationToken);
        if (product is null)
        {
            var created = Product.Create(listing.ExternalId, listing.Title, listing.Url, listing.ImageUrl, category.Name, now);
            if (!created.IsSuccess)
            {
                counters.Errors++;
                logger.LogWarning("Produto {ExternalId} inválido: {Errors}", listing.ExternalId,
                    string.Join("; ", created.ValidationErrors.Select(e => e.ErrorMessage)));
                return;
            }

            product = created.Value;
            productRepository.Add(product);
            await unitOfWork.CommitAsync(cancellationToken); // needs the id for history and promotions
            counters.NewProducts++;
        }
        else
        {
            product.UpdateDetails(listing.Title, listing.Url, listing.ImageUrl);
        }

        var snapshot = PriceSnapshot.Create(product.Id, listing.Price, listing.PixPrice, listing.OriginalPrice, now);
        if (!snapshot.IsSuccess)
        {
            counters.Errors++;
            logger.LogWarning("Preço inválido para {ExternalId}: {Errors}", listing.ExternalId,
                string.Join("; ", snapshot.ValidationErrors.Select(e => e.ErrorMessage)));
            return;
        }

        var lastSnapshot = await priceHistoryRepository.GetLastAsync(product.Id, cancellationToken);
        if (snapshot.Value.HasDifferentPricesThan(lastSnapshot))
        {
            priceHistoryRepository.Add(snapshot.Value);
            counters.PriceChanges++;
        }

        var history = await priceHistoryRepository.GetSinceAsync(product.Id, now - rules.Detection.LowestPriceWindow, cancellationToken);
        var lastPromotion = await promotionRepository.GetLastForProductAsync(product.Id, cancellationToken);

        var evaluation = PromotionEvaluator.Evaluate(product, listing.ToObservedOffer(now), history, lastPromotion, rules);
        switch (evaluation.Outcome)
        {
            case EvaluationOutcome.Created:
                promotionRepository.Add(evaluation.Promotion!);
                counters.Created++;
                logger.LogInformation("Promoção criada para {ExternalId}: {Final} (ref. {Reference}, score {Score})",
                    product.ExternalId, evaluation.Promotion!.FinalValue, evaluation.Promotion.OriginalValue, evaluation.Promotion.Score);
                break;
            case EvaluationOutcome.Filtered:
                counters.Filtered++;
                break;
            case EvaluationOutcome.NotADeal:
                counters.NotADeal++;
                break;
            case EvaluationOutcome.Duplicate:
                counters.Duplicates++;
                break;
            case EvaluationOutcome.Invalid:
                counters.Errors++;
                logger.LogWarning("Promoção inválida para {ExternalId}: {Errors}", product.ExternalId,
                    string.Join("; ", evaluation.Errors?.Select(e => e.ErrorMessage) ?? []));
                break;
        }

        await unitOfWork.CommitAsync(cancellationToken);
    }
}
