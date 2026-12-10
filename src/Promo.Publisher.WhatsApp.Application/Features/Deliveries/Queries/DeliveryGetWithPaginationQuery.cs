using Dapper;
using Promo.Publisher.WhatsApp.Application.DTOs;

namespace Promo.Publisher.WhatsApp.Application.Features.Deliveries.Queries;

public record DeliveryGetWithPaginationQuery(int PageNumber = 1, int PageSize = 20, bool? Succeeded = null)
    : BasePaginationQueryRequest(PageNumber, PageSize), IQuery<PaginatedList<DeliveryDTO>>;

internal class DeliveryGetWithPaginationQueryValidator : AbstractValidator<DeliveryGetWithPaginationQuery>
{
    public DeliveryGetWithPaginationQueryValidator()
    {
        RuleFor(z => z).SetValidator(new BasePaginationQueryRequestValidator());
    }
}

internal class DeliveryGetWithPaginationQueryHandler(
    ISqlConnectionFactory connectionFactory,
    IValidator<DeliveryGetWithPaginationQuery> validator)
    : IQueryHandler<DeliveryGetWithPaginationQuery, PaginatedList<DeliveryDTO>>
{
    public async Task<Result<PaginatedList<DeliveryDTO>>> Handle(DeliveryGetWithPaginationQuery request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return Result.Invalid(validation.Errors.Select(e => new ValidationError(e.PropertyName, e.ErrorMessage)).ToList());

        var builder = new SqlBuilder();
        var count = builder.AddTemplate("""SELECT COUNT(*) FROM "deliveries" d /**where**/""");
        var data = builder.AddTemplate("""
            SELECT d."id", d."candidate_id", c."store", c."product_external_id", d."channel", d."sent_at", d."message_id", d."error"
            FROM "deliveries" d
            JOIN "candidates" c ON c."id" = d."candidate_id"
            /**where**/
            ORDER BY d."sent_at" DESC
            LIMIT @PageSize OFFSET @Offset
            """);

        if (request.Succeeded is true)
            builder.Where(@"d.""error"" IS NULL");
        if (request.Succeeded is false)
            builder.Where(@"d.""error"" IS NOT NULL");

        var parameters = new DynamicParameters(count.Parameters);
        parameters.Add("PageSize", request.PageSize);
        parameters.Add("Offset", (request.PageNumber - 1) * request.PageSize);

        using var connection = await connectionFactory.CreateConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync($"{count.RawSql}; {data.RawSql}", parameters);
        var total = await multi.ReadFirstAsync<int>();
        var items = await multi.ReadAsync<DeliveryDTO>();

        return Result.Success(PaginatedList<DeliveryDTO>.Create(items, total, request.PageNumber, request.PageSize));
    }
}
