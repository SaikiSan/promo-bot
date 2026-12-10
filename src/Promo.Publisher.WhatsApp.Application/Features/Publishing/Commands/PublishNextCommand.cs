using Promo.Publisher.WhatsApp.Application.DTOs;

namespace Promo.Publisher.WhatsApp.Application.Features.Publishing.Commands;

/// <summary>
/// Sends the best candidate now: highest score, not expired, product not sent in the cooldown window.
/// Respects quiet hours and the daily limit unless <paramref name="IgnoreSchedule"/> (manual test sends).
/// </summary>
public record PublishNextCommand(bool IgnoreSchedule = false) : IRequest<Result<PublishResultDTO>>;
