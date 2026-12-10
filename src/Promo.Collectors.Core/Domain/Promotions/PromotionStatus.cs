namespace Promo.Collectors.Core.Domain.Promotions;

/// <summary>Stored as varchar: awaiting_link | sent | expired.</summary>
public enum PromotionStatus
{
    AwaitingLink,
    Sent,
    Expired
}
