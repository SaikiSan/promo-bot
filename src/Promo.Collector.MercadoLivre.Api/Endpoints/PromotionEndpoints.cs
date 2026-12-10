using Promo.Collectors.Core.Application.Common.Models;
using Promo.Collectors.Core.Application.DTOs.Promotions;
using Promo.Collectors.Core.Application.Features.Promotions.Commands;
using Promo.Collectors.Core.Application.Features.Promotions.Queries;

namespace Promo.Collector.MercadoLivre.Api.Endpoints;

public static class PromotionEndpoints
{
    public record SetAffiliateLinkRequest(string AffiliateLink);

    public static void PromotionMapEndpoints(this IEndpointRouteBuilder app)
    {
        var route = app.MapGroup("/promotions")
            .WithTags("Promotions")
            .WithOpenApi()
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        route.MapGet("", PromotionGetWithPagination)
            .Produces<ApiResponse<PaginatedList<PromotionDTO>>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<PaginatedList<PromotionDTO>>>(StatusCodes.Status422UnprocessableEntity)
            .WithSummary("List promotions")
            .WithDescription("Ordered by score. Use status=awaiting_link to list the promotions waiting for an affiliate link.");

        route.MapPatch("{id:long}/affiliate-link", SetAffiliateLink)
            .Produces<ApiResponse<long>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<long>>(StatusCodes.Status404NotFound)
            .Produces<ApiResponse<long>>(StatusCodes.Status422UnprocessableEntity)
            .WithSummary("Set the affiliate link")
            .WithDescription("Regenerates the message with the link, marks the promotion as sent and publishes PromotionFound.");
    }

    public static async Task<IHttpResult> PromotionGetWithPagination(ISender sender, [AsParameters] PromotionGetWithPaginationQuery query)
        => (await sender.Send(query)).ToApiResult();

    public static async Task<IHttpResult> SetAffiliateLink(ISender sender, long id, SetAffiliateLinkRequest request)
        => (await sender.Send(new PromotionSetAffiliateLinkCommand(id, request.AffiliateLink ?? ""))).ToApiResult();
}
