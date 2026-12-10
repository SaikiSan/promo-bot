namespace Promo.Contracts.Promotions;

/// <summary>
/// Published by a collector when a promotion is ready to be sent (it already has an affiliate link).
/// The message is written by the collector; the publisher only picks which one to send.
/// <see cref="ProductExternalId"/> (the store's product id, e.g. MLB123456789) lets the publisher
/// avoid sending the same product twice within 24 h, since every collection creates a new promotion.
/// </summary>
public record PromotionFound(
    string Store,
    long PromotionId,
    string ProductExternalId,
    decimal Score,
    string Message,
    string? ImageUrl,
    string AffiliateLink,
    DateTimeOffset ExpiresAt);
