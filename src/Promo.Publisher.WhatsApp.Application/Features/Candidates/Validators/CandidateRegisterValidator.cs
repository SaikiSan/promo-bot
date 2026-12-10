using Promo.Publisher.WhatsApp.Application.Features.Candidates.Commands;
using Promo.Publisher.WhatsApp.Domain.Candidates;

namespace Promo.Publisher.WhatsApp.Application.Features.Candidates.Validators;

public class CandidateRegisterValidator : AbstractValidator<CandidateRegisterCommand>
{
    public CandidateRegisterValidator()
    {
        RuleFor(x => x.Store).NotEmpty().MaximumLength(Candidate.StoreMaxLength);
        RuleFor(x => x.PromotionId).GreaterThan(0);
        RuleFor(x => x.ProductExternalId).NotEmpty().MaximumLength(Candidate.ProductExternalIdMaxLength);
        RuleFor(x => x.Message).NotEmpty();
        RuleFor(x => x.AffiliateLink).NotEmpty();
    }
}
