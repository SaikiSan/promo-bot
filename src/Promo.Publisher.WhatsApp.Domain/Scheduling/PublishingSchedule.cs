namespace Promo.Publisher.WhatsApp.Domain.Scheduling;

/// <summary>Quiet hours and daily limit, evaluated in the group's local time zone.</summary>
public sealed class PublishingSchedule
{
    /// <summary>Quiet hours start (local hour, 0-23). Equal to <see cref="QuietEndHour"/> = no quiet hours.</summary>
    public int QuietStartHour { get; init; } = 23;
    /// <summary>Quiet hours end (local hour, exclusive).</summary>
    public int QuietEndHour { get; init; } = 7;
    /// <summary>Maximum successful sends per local day. 0 = no limit.</summary>
    public int DailyLimit { get; init; } = 20;

    /// <summary>True inside [start, end), supporting ranges that cross midnight (e.g. 23h–7h).</summary>
    public bool IsQuietTime(DateTimeOffset localNow)
    {
        if (QuietStartHour == QuietEndHour)
            return false;

        var hour = localNow.Hour;
        return QuietStartHour < QuietEndHour
            ? hour >= QuietStartHour && hour < QuietEndHour
            : hour >= QuietStartHour || hour < QuietEndHour;
    }

    public bool IsDailyLimitReached(int sentToday) => DailyLimit > 0 && sentToday >= DailyLimit;

    /// <summary>Start of the local day of <paramref name="localNow"/>, as a UTC instant (Npgsql only writes UTC).</summary>
    public static DateTimeOffset StartOfLocalDay(DateTimeOffset localNow)
        => new DateTimeOffset(localNow.Date, localNow.Offset).ToUniversalTime();
}
