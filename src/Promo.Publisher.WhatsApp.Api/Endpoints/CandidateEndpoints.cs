using Promo.Publisher.WhatsApp.Application.Common.Models;
using Promo.Publisher.WhatsApp.Application.DTOs;
using Promo.Publisher.WhatsApp.Application.Features.Candidates.Queries;
using Promo.Publisher.WhatsApp.Application.Features.Deliveries.Queries;
using Promo.Publisher.WhatsApp.Application.Features.Publishing.Commands;

namespace Promo.Publisher.WhatsApp.Api.Endpoints;

public static class CandidateEndpoints
{
    public static void CandidateMapEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/candidates").WithTags("Candidates").WithOpenApi()
            .MapGet("", CandidateGetWithPagination)
            .Produces<ApiResponse<PaginatedList<CandidateDTO>>>(StatusCodes.Status200OK)
            .WithSummary("List candidates (highest score first)")
            .WithDescription("pendingOnly=true: only candidates not sent yet and not expired.");

        app.MapGroup("/deliveries").WithTags("Deliveries").WithOpenApi()
            .MapGet("", DeliveryGetWithPagination)
            .Produces<ApiResponse<PaginatedList<DeliveryDTO>>>(StatusCodes.Status200OK)
            .WithSummary("List send attempts (latest first)")
            .WithDescription("succeeded=true/false filters successful sends or errors.");

        app.MapGroup("/publishing").WithTags("Publishing").WithOpenApi()
            .MapPost("send-next", SendNext)
            .Produces<ApiResponse<PublishResultDTO>>(StatusCodes.Status200OK)
            .WithSummary("Send the best candidate now")
            .WithDescription("Same choice as the periodic job. ignoreSchedule=true skips quiet hours and the daily limit (manual tests).");
    }

    public static async Task<IHttpResult> CandidateGetWithPagination(ISender sender, [AsParameters] CandidateGetWithPaginationQuery query)
        => (await sender.Send(query)).ToApiResult();

    public static async Task<IHttpResult> DeliveryGetWithPagination(ISender sender, [AsParameters] DeliveryGetWithPaginationQuery query)
        => (await sender.Send(query)).ToApiResult();

    public static async Task<IHttpResult> SendNext(ISender sender, bool? ignoreSchedule, CancellationToken cancellationToken)
        => (await sender.Send(new PublishNextCommand(ignoreSchedule ?? false), cancellationToken)).ToApiResult();
}
