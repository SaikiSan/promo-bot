using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Promo.Collectors.Core.Domain.Promotions;

namespace Promo.Collector.MercadoLivre.Infrastructure.Data.Converters;

/// <summary>Stores <see cref="PromotionStatus"/> as awaiting_link | sent | expired.</summary>
public sealed class PromotionStatusConverter() : ValueConverter<PromotionStatus, string>(
    status => ToDatabase(status),
    value => FromDatabase(value))
{
    public const string AwaitingLink = "awaiting_link";
    public const string Sent = "sent";
    public const string Expired = "expired";

    public static string ToDatabase(PromotionStatus status) => status switch
    {
        PromotionStatus.AwaitingLink => AwaitingLink,
        PromotionStatus.Sent => Sent,
        PromotionStatus.Expired => Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static PromotionStatus FromDatabase(string value) => value switch
    {
        AwaitingLink => PromotionStatus.AwaitingLink,
        Sent => PromotionStatus.Sent,
        Expired => PromotionStatus.Expired,
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };
}
