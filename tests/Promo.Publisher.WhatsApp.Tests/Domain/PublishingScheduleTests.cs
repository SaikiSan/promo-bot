using Promo.Publisher.WhatsApp.Domain.Scheduling;

namespace Promo.Publisher.WhatsApp.Tests.Domain;

[TestFixture]
public class PublishingScheduleTests
{
    private static DateTimeOffset At(int hour, int minute = 0) => new(2026, 11, 20, hour, minute, 0, TimeSpan.FromHours(-3));

    [TestCase(22, 59, false)]
    [TestCase(23, 0, true)]
    [TestCase(2, 0, true)]
    [TestCase(6, 59, true)]
    [TestCase(7, 0, false)]
    [TestCase(12, 0, false)]
    public void QuietHours_CrossingMidnight(int hour, int minute, bool quiet)
        => new PublishingSchedule { QuietStartHour = 23, QuietEndHour = 7 }.IsQuietTime(At(hour, minute)).Should().Be(quiet);

    [TestCase(12, false)]
    [TestCase(13, true)]
    [TestCase(14, true)]
    [TestCase(15, false)]
    public void QuietHours_WithinTheDay(int hour, bool quiet)
        => new PublishingSchedule { QuietStartHour = 13, QuietEndHour = 15 }.IsQuietTime(At(hour)).Should().Be(quiet);

    [Test]
    public void QuietHours_StartEqualToEnd_ShouldBeDisabled()
    {
        var schedule = new PublishingSchedule { QuietStartHour = 0, QuietEndHour = 0 };
        Enumerable.Range(0, 24).Select(h => schedule.IsQuietTime(At(h))).Should().OnlyContain(quiet => !quiet);
    }

    [TestCase(20, 19, false)]
    [TestCase(20, 20, true)]
    [TestCase(0, 1000, false)]
    public void DailyLimit(int limit, int sentToday, bool reached)
        => new PublishingSchedule { DailyLimit = limit }.IsDailyLimitReached(sentToday).Should().Be(reached);

    [Test]
    public void StartOfLocalDay_ShouldBeLocalMidnightInUtc()
    {
        var start = PublishingSchedule.StartOfLocalDay(At(1, 30));

        start.Should().Be(new DateTimeOffset(2026, 11, 20, 3, 0, 0, TimeSpan.Zero));
        start.Offset.Should().Be(TimeSpan.Zero);
    }
}
