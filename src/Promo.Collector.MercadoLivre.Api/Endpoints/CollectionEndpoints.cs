using Microsoft.Extensions.Options;
using Promo.Collectors.Core.Application.Configurations;
using Promo.Collectors.Core.Application.DTOs.Collections;
using Promo.Collectors.Core.Application.Features.Collections.Commands;

namespace Promo.Collector.MercadoLivre.Api.Endpoints;

public static class CollectionEndpoints
{
    public record CategoryResponse(string Name, bool Enabled, int IntervalMinutes, IReadOnlyList<string> SearchTerms);

    public static void CollectionMapEndpoints(this IEndpointRouteBuilder app)
    {
        var route = app.MapGroup("/collections")
            .WithTags("Collections")
            .WithOpenApi()
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        route.MapGet("categories", GetCategories)
            .Produces<ApiResponse<IReadOnlyList<CategoryResponse>>>(StatusCodes.Status200OK)
            .WithSummary("List configured categories");

        route.MapPost("{category}/run", RunCategory)
            .Produces<ApiResponse<CollectionSummaryDTO>>(StatusCodes.Status200OK)
            .Produces<ApiResponse<CollectionSummaryDTO>>(StatusCodes.Status404NotFound)
            .Produces<ApiResponse<CollectionSummaryDTO>>(StatusCodes.Status503ServiceUnavailable)
            .WithSummary("Run the collection of a category now")
            .WithDescription("Same as the periodic job, for one category. Returns what was found.");
    }

    public static IHttpResult GetCategories(IOptions<CollectionOptions> options)
    {
        var settings = options.Value;
        IReadOnlyList<CategoryResponse> categories = settings.Categories
            .Select(c => new CategoryResponse(c.Name, c.Enabled, (int)settings.IntervalFor(c).TotalMinutes, c.SearchTerms))
            .ToList();
        return Result.Success(categories).ToApiResult();
    }

    public static async Task<IHttpResult> RunCategory(ISender sender, string category, CancellationToken cancellationToken)
        => (await sender.Send(new CollectCategoryCommand(category), cancellationToken)).ToApiResult();
}
