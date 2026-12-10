using Dapper;

namespace Promo.Collectors.Core.Application.Features.Promotions.Queries;

/// <summary>
/// Table names are unqualified: each collector's connection uses its own schema as search_path
/// (ml, amazon, shopee...), so the same SQL serves every collector.
/// </summary>
internal static class PromotionQueries
{
    private const string Columns = """
        p."id", p."product_id", pr."external_id" AS "product_external_id", pr."name" AS "product_name",
        pr."url" AS "product_url", pr."image_url" AS "product_image_url", pr."category",
        p."original_value", p."final_value", p."pix_value", p."discount_pct",
        p."discount_types"::text[] AS "discount_types", p."coupon_code", p."event_name",
        p."interest_free_installments", p."affiliate_link", p."message", p."score", p."status",
        p."created_at", p."expires_at"
        """;

    internal static (string CountSql, string DataSql, DynamicParameters Parameters) Build(PromotionGetWithPaginationQuery r)
    {
        var builder = new SqlBuilder();
        var countTemplate = builder.AddTemplate("""
            SELECT COUNT(*) FROM "promotions" p JOIN "products" pr ON pr."id" = p."product_id" /**where**/
            """);
        var dataTemplate = builder.AddTemplate($"""
            SELECT {Columns}
            FROM "promotions" p
            JOIN "products" pr ON pr."id" = p."product_id"
            /**where**/
            ORDER BY p."score" DESC, p."created_at" DESC
            LIMIT @PageSize OFFSET @Offset
            """);

        if (!string.IsNullOrWhiteSpace(r.Status))
            builder.Where(@"p.""status"" = @Status", new { r.Status });
        if (!string.IsNullOrWhiteSpace(r.Category))
            builder.Where(@"pr.""category"" = @Category", new { r.Category });

        var parameters = new DynamicParameters(countTemplate.Parameters);
        parameters.Add("PageSize", r.PageSize);
        parameters.Add("Offset", (r.PageNumber - 1) * r.PageSize);

        return (countTemplate.RawSql, dataTemplate.RawSql, parameters);
    }
}
