using FluentValidation.Results;

namespace Promo.Publisher.WhatsApp.Application.Features._Shared.Handlers;

internal abstract class BaseHandler<TCommand>(IValidator<TCommand>? validator = null)
    : IRequestHandler<TCommand, Result<long>>
    where TCommand : IBaseCommand
{
    public async Task<Result<long>> Handle(TCommand request, CancellationToken cancellationToken)
    {
        if (validator is not null)
        {
            var validation = await validator.ValidateAsync(request, cancellationToken);
            if (!validation.IsValid)
                return Result.Invalid(ValidationResult(validation));
        }

        return await ExecuteAsync(request, cancellationToken);
    }

    protected abstract Task<Result<long>> ExecuteAsync(TCommand command, CancellationToken cancellationToken);

    protected static List<ValidationError> ValidationResult(ValidationResult validationResult)
        => validationResult.Errors
            .Select(e => new ValidationError(e.PropertyName, e.ErrorMessage))
            .ToList();
}
