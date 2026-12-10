using Promo.Publisher.WhatsApp.Domain.Scheduling;

namespace Promo.Publisher.WhatsApp.Application.Configurations;

/// <summary>Section "Publisher".</summary>
public sealed class PublisherOptions
{
    public const string SectionName = "Publisher";

    /// <summary>Turns the periodic sending job on/off.</summary>
    public bool Enabled { get; init; } = true;
    public int StartupDelaySeconds { get; init; } = 30;
    /// <summary>One send every N minutes.</summary>
    public int IntervalMinutes { get; init; } = 20;
    /// <summary>Random extra wait (0..N seconds) added to each interval, so sends do not look robotic.</summary>
    public int RandomDelaySeconds { get; init; } = 45;
    /// <summary>A product (store + external id) is not sent again within this window.</summary>
    public int ProductCooldownHours { get; init; } = 24;
    /// <summary>Failed attempts after which a candidate is skipped.</summary>
    public int MaxAttemptsPerCandidate { get; init; } = 3;
    /// <summary>IANA time zone of the quiet hours and of the daily limit.</summary>
    public string TimeZone { get; init; } = "America/Sao_Paulo";
    public PublishingSchedule Schedule { get; init; } = new();

    public TimeZoneInfo ResolveTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(TimeZone);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Containers without tzdata: Brazil has had no DST since 2019.
            return TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "BRT", "BRT");
        }
    }
}
