namespace Promo.Publisher.WhatsApp.Application.Features._Shared.Validators;

public class BasePaginationQueryRequestValidator : AbstractValidator<BasePaginationQueryRequest>
{
    public BasePaginationQueryRequestValidator()
    {
        RuleFor(x => x.PageNumber).GreaterThanOrEqualTo(1).WithMessage("{PropertyName} must be at least 1");
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("{PropertyName} must be between 1 and 100");
    }
}
