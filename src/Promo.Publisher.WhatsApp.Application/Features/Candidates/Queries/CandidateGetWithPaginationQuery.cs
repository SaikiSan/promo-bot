using Dapper;
using Promo.Publisher.WhatsApp.Application.DTOs;

namespace Promo.Publisher.WhatsApp.Application.Features.Candidates.Queries;

/// <param name="PendingOnly">Only candidates not sent yet and not expired.</param>
public record CandidateGetWithPaginationQuery(int PageNumber = 1, int PageSize = 20, bool PendingOnly = false)
    : BasePaginationQueryRequest(PageNumber, PageSize), IQuery<PaginatedList<CandidateDTO>>;

internal class CandidateGetWithPaginationQueryValidator : AbstractValidator<CandidateGetWithPaginationQuery>
{
    public CandidateGetWithPaginationQueryValidator()
    {
        RuleFor(z => z).SetValidator(new BasePaginationQueryRequestValidator());
    }
}

internal class CandidateGetWithPaginationQueryHandler(
    ISqlConnectionFactory connectionFactory,
    IValidator<CandidateGetWithPaginationQuery> validator,
    TimeProvider timeProvider)
    : IQueryHandler<CandidateGetWithPaginationQuery, PaginatedList<CandidateDTO>>
{
    public async Task<Result<PaginatedList<CandidateDTO>>> Handle(CandidateGetWithPaginationQuery request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return Result.Invalid(validation.Errors.Select(e => new ValidationError(e.PropertyName, e.ErrorMessage)).ToList());

        var builder = new SqlBuilder();
        var count = builder.AddTemplate("""SELECT COUNT(*) FROM "candidates" c /**where**/""");
        var data = builder.AddTemplate("""
            SELECT c."id", c."store", c."promotion_id", c."product_external_id", c."score", c."message", c."image_url",
                   c."affiliate_link", c."expires_at", c."received_at",
                   (SELECT COUNT(*) FROM "deliveries" d WHERE d."candidate_id" = c."id" AND d."error" IS NOT NULL)::int AS "failed_attempts",
                   (SELECT MIN(d."sent_at") FROM "deliveries" d WHERE d."candidate_id" = c."id" AND d."error" IS NULL) AS "sent_at"
            FROM "candidates" c
            /**where**/
            ORDER BY c."score" DESC, c."received_at"
            LIMIT @PageSize OFFSET @Offset
            """);

        if (request.PendingOnly)
        {
            builder.Where(@"c.""expires_at"" > @Now", new { Now = timeProvider.GetUtcNow() });
            builder.Where(@"NOT EXISTS (SELECT 1 FROM ""deliveries"" d WHERE d.""candidate_id"" = c.""id"" AND d.""error"" IS NULL)");
        }

        var parameters = new DynamicParameters(count.Parameters);
        parameters.Add("PageSize", request.PageSize);
        parameters.Add("Offset", (request.PageNumber - 1) * request.PageSize);

        using var connection = await connectionFactory.CreateConnectionAsync(cancellationToken);
        using var multi = await connection.QueryMultipleAsync($"{count.RawSql}; {data.RawSql}", parameters);
        var total = await multi.ReadFirstAsync<int>();
        var items = await multi.ReadAsync<CandidateDTO>();

        return Result.Success(PaginatedList<CandidateDTO>.Create(items, total, request.PageNumber, request.PageSize));
    }
}
