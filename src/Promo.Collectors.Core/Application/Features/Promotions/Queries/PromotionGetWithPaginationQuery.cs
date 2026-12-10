using Dapper;
using Promo.Collectors.Core.Application.DTOs.Promotions;

namespace Promo.Collectors.Core.Application.Features.Promotions.Queries;

/// <param name="Status">awaiting_link | sent | expired (all when empty).</param>
public record PromotionGetWithPaginationQuery(
    int PageNumber = 1,
    int PageSize = 10,
    string? Status = null,
    string? Category = null
) : BasePaginationQueryRequest(PageNumber, PageSize),
    IQuery<PaginatedList<PromotionDTO>>;

internal class PromotionGetWithPaginationQueryValidator : AbstractValidator<PromotionGetWithPaginationQuery>
{
    public static readonly string[] Statuses = ["awaiting_link", "sent", "expired"];

    public PromotionGetWithPaginationQueryValidator()
    {
        RuleFor(z => z).SetValidator(new BasePaginationQueryRequestValidator());

        RuleFor(z => z.Status)
            .Must(s => s is null || Statuses.Contains(s))
            .WithMessage($"{{PropertyName}} must be one of: {string.Join(", ", Statuses)}");
    }
}

internal class PromotionGetWithPaginationQueryHandler(
    ISqlConnectionFactory connectionFactory,
    IValidator<PromotionGetWithPaginationQuery> validator)
    : IQueryHandler<PromotionGetWithPaginationQuery, PaginatedList<PromotionDTO>>
{
    public async Task<Result<PaginatedList<PromotionDTO>>> Handle(PromotionGetWithPaginationQuery request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return Result.Invalid(validation.Errors.Select(e => new ValidationError(e.PropertyName, e.ErrorMessage)).ToList());

        var (countSql, dataSql, parameters) = PromotionQueries.Build(request);

        using var connection = await connectionFactory.CreateConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync($"{countSql}; {dataSql}", parameters);
        var total = await multi.ReadFirstAsync<int>();
        var items = await multi.ReadAsync<PromotionDTO>();

        return Result.Success(PaginatedList<PromotionDTO>.Create(items, total, request.PageNumber, request.PageSize));
    }
}
