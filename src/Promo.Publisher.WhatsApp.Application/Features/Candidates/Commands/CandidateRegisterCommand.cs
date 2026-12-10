using Promo.Contracts.Promotions;

namespace Promo.Publisher.WhatsApp.Application.Features.Candidates.Commands;

/// <summary>Stores a PromotionFound as a send candidate. Idempotent by (Store, PromotionId).</summary>
public record CandidateRegisterCommand(
    string Store,
    long PromotionId,
    string ProductExternalId,
    decimal Score,
    string Message,
    string? ImageUrl,
    string AffiliateLink,
    DateTimeOffset ExpiresAt) : IBaseCommand
{
    public static CandidateRegisterCommand From(PromotionFound message) => new(
        message.Store, message.PromotionId, message.ProductExternalId, message.Score,
        message.Message, message.ImageUrl, message.AffiliateLink, message.ExpiresAt);
}
