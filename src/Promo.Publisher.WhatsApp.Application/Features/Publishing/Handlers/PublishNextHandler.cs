using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Promo.Publisher.WhatsApp.Application.Configurations;
using Promo.Publisher.WhatsApp.Application.DTOs;
using Promo.Publisher.WhatsApp.Application.Features.Publishing.Commands;
using Promo.Publisher.WhatsApp.Domain.Candidates;
using Promo.Publisher.WhatsApp.Domain.Deliveries;
using Promo.Publisher.WhatsApp.Domain.Scheduling;

namespace Promo.Publisher.WhatsApp.Application.Features.Publishing.Handlers;

internal sealed class PublishNextHandler(
    IOptions<PublisherOptions> options,
    ICandidateRepository candidateRepository,
    IDeliveryRepository deliveryRepository,
    IWhatsAppSender whatsApp,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<PublishNextHandler> logger)
    : IRequestHandler<PublishNextCommand, Result<PublishResultDTO>>
{
    public async Task<Result<PublishResultDTO>> Handle(PublishNextCommand request, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = timeProvider.GetUtcNow();
        var localNow = TimeZoneInfo.ConvertTime(now, settings.ResolveTimeZone());

        if (!request.IgnoreSchedule)
        {
            if (settings.Schedule.IsQuietTime(localNow))
                return Result.Success(new PublishResultDTO(PublishOutcome.QuietHours));

            var sentToday = await deliveryRepository.CountSuccessfulSinceAsync(PublishingSchedule.StartOfLocalDay(localNow), cancellationToken);
            if (settings.Schedule.IsDailyLimitReached(sentToday))
                return Result.Success(new PublishResultDTO(PublishOutcome.DailyLimitReached));
        }

        var candidate = await candidateRepository.GetNextToSendAsync(
            now, now.AddHours(-settings.ProductCooldownHours), settings.MaxAttemptsPerCandidate, cancellationToken);
        if (candidate is null)
            return Result.Success(new PublishResultDTO(PublishOutcome.NothingToSend));

        // Do not burn attempts while the WhatsApp session is down (sends hang until timeout in that state).
        var connection = await whatsApp.GetConnectionAsync(cancellationToken);
        if (!connection.IsSuccess || !connection.Value.IsConnected)
        {
            var reason = connection.IsSuccess ? $"state '{connection.Value.State}'" : string.Join("; ", connection.Errors);
            logger.LogWarning("WhatsApp desconectado ({Reason}); envio adiado", reason);
            return Result.Success(new PublishResultDTO(PublishOutcome.WhatsAppDisconnected, candidate.Id, Error: reason));
        }

        var sent = await whatsApp.SendAsync(candidate.Message, candidate.ImageUrl, cancellationToken);
        var sentAt = timeProvider.GetUtcNow();
        var delivery = sent.IsSuccess
            ? Delivery.Success(candidate.Id, sent.Value, sentAt)
            : Delivery.Failure(candidate.Id, string.Join("; ", sent.Errors.DefaultIfEmpty(sent.Status.ToString())), sentAt);

        deliveryRepository.Add(delivery);
        await unitOfWork.CommitAsync(cancellationToken);

        if (sent.IsSuccess)
        {
            logger.LogInformation("Candidata {CandidateId} ({Store}/{ProductExternalId}, score {Score}) enviada: {MessageId}",
                candidate.Id, candidate.Store, candidate.ProductExternalId, candidate.Score, sent.Value);
            return Result.Success(new PublishResultDTO(PublishOutcome.Sent, candidate.Id, delivery.Id, sent.Value));
        }

        logger.LogWarning("Falha ao enviar a candidata {CandidateId}: {Error}", candidate.Id, delivery.Error);
        return Result.Success(new PublishResultDTO(PublishOutcome.Failed, candidate.Id, delivery.Id, Error: delivery.Error));
    }
}
