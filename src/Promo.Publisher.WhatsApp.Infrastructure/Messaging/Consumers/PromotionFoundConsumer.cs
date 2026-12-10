using MassTransit;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Promo.Contracts.Promotions;
using Promo.Publisher.WhatsApp.Application.Features.Candidates.Commands;
using Promo.Publisher.WhatsApp.Infrastructure.Data.Configurations;

namespace Promo.Publisher.WhatsApp.Infrastructure.Messaging.Consumers;

/// <summary>
/// Stores every PromotionFound as a candidate. Idempotent: redeliveries (and races between two deliveries of the
/// same event) end in the unique index (store, promotion_id) and are acknowledged. Invalid events are logged and
/// dropped, since retrying would not fix them; anything else is retried by MassTransit.
/// </summary>
internal sealed class PromotionFoundConsumer(ISender sender, ILogger<PromotionFoundConsumer> logger) : IConsumer<PromotionFound>
{
    public async Task Consume(ConsumeContext<PromotionFound> context)
    {
        var message = context.Message;
        try
        {
            var result = await sender.Send(CandidateRegisterCommand.From(message), context.CancellationToken);
            if (result.Status == ResultStatus.Invalid)
                logger.LogWarning("PromotionFound {Store}/{PromotionId} inválido, descartado: {Errors}",
                    message.Store, message.PromotionId, string.Join("; ", result.ValidationErrors.Select(e => e.ErrorMessage)));
            else if (!result.IsSuccess)
                throw new InvalidOperationException($"Could not register candidate {message.Store}/{message.PromotionId}: {result.Status} {string.Join("; ", result.Errors)}");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: CandidateConfiguration.StorePromotionUniqueIndex
                                           })
        {
            logger.LogInformation("Candidata {Store}/{PromotionId} já registrada (entrega concorrente)", message.Store, message.PromotionId);
        }
    }
}

internal sealed class PromotionFoundConsumerDefinition : ConsumerDefinition<PromotionFoundConsumer>
{
    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<PromotionFoundConsumer> consumerConfigurator,
        IRegistrationContext context)
    {
        endpointConfigurator.UseMessageRetry(r => r.Exponential(5, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), TimeSpan.FromSeconds(2)));
    }
}
