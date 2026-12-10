using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Promo.Publisher.WhatsApp.Application.Configurations;
using Promo.Publisher.WhatsApp.Application.DTOs;
using Promo.Publisher.WhatsApp.Application.Features.Publishing.Commands;
using Promo.Publisher.WhatsApp.Domain.Deliveries;

namespace Promo.Publisher.WhatsApp.Infrastructure.Jobs.Publishing;

/// <summary>
/// Every minute, if at least Publisher:IntervalMinutes (+ a random 0..RandomDelaySeconds) passed since the last
/// send attempt, tries to send the best candidate. Quiet hours, the daily limit, an empty queue and a disconnected
/// WhatsApp do not count as attempts, so the next candidate goes out as soon as possible after them.
/// </summary>
internal sealed class PublishingWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<PublisherOptions> options,
    TimeProvider timeProvider,
    ILogger<PublishingWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Envio periódico desabilitado (Publisher:Enabled = false)");
            return;
        }

        logger.LogInformation("Envio periódico a cada {Interval} min (+ até {Jitter} s aleatórios)", settings.IntervalMinutes, settings.RandomDelaySeconds);

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(settings.StartupDelaySeconds), timeProvider, stoppingToken);

            var nextAttempt = await NextAttemptAfterRestartAsync(settings, stoppingToken);
            using var timer = new PeriodicTimer(Tick, timeProvider);
            do
            {
                if (timeProvider.GetUtcNow() < nextAttempt)
                    continue;

                var outcome = await RunAsync(stoppingToken);
                if (outcome is PublishOutcome.Sent or PublishOutcome.Failed)
                    nextAttempt = timeProvider.GetUtcNow() + NextInterval(settings);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private static TimeSpan NextInterval(PublisherOptions settings)
        => TimeSpan.FromMinutes(settings.IntervalMinutes)
           + TimeSpan.FromSeconds(Random.Shared.Next(0, Math.Max(0, settings.RandomDelaySeconds) + 1));

    private async Task<DateTimeOffset> NextAttemptAfterRestartAsync(PublisherOptions settings, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var last = await scope.ServiceProvider.GetRequiredService<IDeliveryRepository>().GetLastAttemptAtAsync(cancellationToken);
            return last is null ? DateTimeOffset.MinValue : last.Value + NextInterval(settings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Não foi possível ler o último envio; o intervalo começa agora");
            return timeProvider.GetUtcNow() + NextInterval(settings);
        }
    }

    private async Task<PublishOutcome?> RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(new PublishNextCommand(), cancellationToken);
            if (!result.IsSuccess)
            {
                logger.LogWarning("Envio falhou: {Status} {Errors}", result.Status, string.Join("; ", result.Errors));
                return null;
            }

            if (result.Value.Outcome is not PublishOutcome.NothingToSend)
                logger.LogDebug("Envio: {Outcome}", result.Value.Outcome);
            return result.Value.Outcome;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Erro no envio periódico");
            return null;
        }
    }
}
