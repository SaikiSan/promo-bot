using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Promo.Collectors.Core.Application.Configurations;
using Promo.Collectors.Core.Application.Features.Collections.Commands;
using Promo.Collectors.Core.Application.Features.Promotions.Commands;

namespace Promo.Collector.MercadoLivre.Infrastructure.Jobs.Collection;

/// <summary>
/// Every minute: expires overdue promotions and runs the collection of each enabled category whose interval
/// (Collection:IntervalMinutes, overridable per category) has elapsed. Categories run one at a time.
/// </summary>
internal sealed class CollectionWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<CollectionOptions> options,
    TimeProvider timeProvider,
    ILogger<CollectionWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(1);
    private readonly Dictionary<string, DateTimeOffset> _lastRun = new(StringComparer.OrdinalIgnoreCase);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Coleta periódica desabilitada (Collection:Enabled = false)");
            return;
        }

        logger.LogInformation("Coleta periódica de {Count} categoria(s)", settings.Categories.Count(c => c.Enabled));

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(settings.StartupDelaySeconds), stoppingToken);

            using var timer = new PeriodicTimer(Tick);
            do
            {
                await RunDueCategoriesAsync(settings, stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task RunDueCategoriesAsync(CollectionOptions settings, CancellationToken stoppingToken)
    {
        await SendAsync(new PromotionsExpireCommand(), "expiração de promoções", stoppingToken);

        foreach (var category in settings.Categories.Where(c => c.Enabled))
        {
            var now = timeProvider.GetUtcNow();
            if (_lastRun.TryGetValue(category.Name, out var last) && now - last < settings.IntervalFor(category))
                continue;

            _lastRun[category.Name] = now;
            await SendAsync(new CollectCategoryCommand(category.Name), $"coleta de {category.Name}", stoppingToken);
        }
    }

    private async Task SendAsync<TResponse>(IRequest<TResponse> request, string description, CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Falha na {Description}", description);
        }
    }
}
