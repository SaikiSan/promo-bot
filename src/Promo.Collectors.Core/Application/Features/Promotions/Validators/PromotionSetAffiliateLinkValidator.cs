using Promo.Collectors.Core.Application.Features.Promotions.Commands;

namespace Promo.Collectors.Core.Application.Features.Promotions.Validators;

public class PromotionSetAffiliateLinkValidator : AbstractValidator<PromotionSetAffiliateLinkCommand>
{
    public const int AffiliateLinkMaxLength = 2000;

    public PromotionSetAffiliateLinkValidator()
    {
        RuleFor(x => x.PromotionId).GreaterThan(0);

        RuleFor(x => x.AffiliateLink)
            .NotEmpty().WithMessage("{PropertyName} is required")
            .MaximumLength(AffiliateLinkMaxLength)
            .Must(BeHttpUrl).WithMessage("{PropertyName} must be an absolute http(s) url");
    }

    private static bool BeHttpUrl(string? link)
        => Uri.TryCreate(link?.Trim(), UriKind.Absolute, out var uri)
           && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
