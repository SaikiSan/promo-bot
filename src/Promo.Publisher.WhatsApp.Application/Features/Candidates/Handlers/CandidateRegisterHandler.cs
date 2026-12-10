using Microsoft.Extensions.Logging;
using Promo.Publisher.WhatsApp.Application.Features.Candidates.Commands;
using Promo.Publisher.WhatsApp.Domain.Candidates;

namespace Promo.Publisher.WhatsApp.Application.Features.Candidates.Handlers;

internal sealed class CandidateRegisterHandler(
    IValidator<CandidateRegisterCommand> validator,
    ICandidateRepository candidateRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<CandidateRegisterHandler> logger)
    : BaseHandler<CandidateRegisterCommand>(validator)
{
    protected override async Task<Result<long>> ExecuteAsync(CandidateRegisterCommand command, CancellationToken cancellationToken)
    {
        // Idempotency guard: a redelivered event returns the existing candidate.
        var existing = await candidateRepository.GetByStoreAndPromotionAsync(command.Store, command.PromotionId, cancellationToken);
        if (existing is not null)
        {
            logger.LogInformation("Candidata {Store}/{PromotionId} já registrada ({CandidateId})", command.Store, command.PromotionId, existing.Id);
            return Result.Success(existing.Id);
        }

        var created = Candidate.Create(
            command.Store, command.PromotionId, command.ProductExternalId, command.Score, command.Message,
            command.ImageUrl, command.AffiliateLink, command.ExpiresAt, timeProvider.GetUtcNow());
        if (!created.IsSuccess)
            return Result.Invalid(created.ValidationErrors);

        candidateRepository.Add(created.Value);
        await unitOfWork.CommitAsync(cancellationToken);

        logger.LogInformation("Candidata {CandidateId} registrada: {Store}/{PromotionId} ({ProductExternalId}), score {Score}",
            created.Value.Id, command.Store, command.PromotionId, command.ProductExternalId, command.Score);

        return Result.Success(created.Value.Id);
    }
}
