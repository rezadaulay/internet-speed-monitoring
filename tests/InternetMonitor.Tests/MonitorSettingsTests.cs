using System.Text.Json;
using InternetMonitor.Core;

namespace InternetMonitor.Tests;

public class MonitorSettingsTests
{
    [Fact]
    public void DefaultsMatchCustomerServiceConfiguration()
    {
        var settings = new MonitorSettings();
        Assert.True(settings.IsValid());
        Assert.Equal(30m, settings.MinimumMbps);
        Assert.Equal(15, settings.ConnectionSeconds);
        Assert.Equal(300, settings.SpeedIntervalSeconds);
        Assert.True(settings.NotificationsEnabled);
        Assert.True(settings.NotificationSoundEnabled);
        Assert.True(settings.StartWithWindows);
    }

    [Fact]
    public void OlderSettingsEnableSoundByDefaultAndAllowDisablingIt()
    {
        var old = JsonSerializer.Deserialize<MonitorSettings>("""{"NotificationsEnabled":true}""");
        Assert.True(old!.NotificationSoundEnabled);
        var muted = old with { NotificationSoundEnabled = false };
        Assert.False(JsonSerializer.Deserialize<MonitorSettings>(JsonSerializer.Serialize(muted))!.NotificationSoundEnabled);
    }

    [Theory]
    [InlineData("0", false)]
    [InlineData("-1", false)]
    [InlineData("0.1", true)]
    [InlineData("30", true)]
    [InlineData("10000", true)]
    [InlineData("10000.1", false)]
    public void ThresholdRespectsSupportedRange(string value, bool valid)
    {
        var settings = new MonitorSettings { MinimumMbps = decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture) };
        Assert.Equal(valid, settings.IsValid());
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    [InlineData(17, true)]
    [InlineData(301, true)]
    [InlineData(MonitorSettings.MaximumIntervalSeconds, true)]
    [InlineData(MonitorSettings.MaximumIntervalSeconds + 1, false)]
    public void BothIntervalsAcceptCustomSecondsWithMinimumFive(int seconds, bool valid)
    {
        Assert.Equal(valid, new MonitorSettings { ConnectionSeconds = seconds }.IsValid());
        Assert.Equal(valid, new MonitorSettings { SpeedIntervalSeconds = seconds }.IsValid());
    }

    [Theory]
    [InlineData(5, 69120)]
    [InlineData(60, 5760)]
    [InlineData(300, 1152)]
    [InlineData(900, 384)]
    public void SpeedIntervalDeterminesDailyDataEstimate(int seconds, double megabytes)
    {
        var settings = new MonitorSettings { SpeedIntervalSeconds = seconds };
        Assert.True(settings.IsValid());
        Assert.Equal(megabytes, settings.EstimatedMegabytesPerDay);
    }

    [Theory]
    [InlineData(2, 120)]
    [InlineData(5, 300)]
    [InlineData(10, 600)]
    [InlineData(15, 900)]
    public void MigratesExistingMinuteSettings(int minutes, int seconds)
    {
        string json = $$"""{"MinimumMbps":42,"ConnectionSeconds":30,"IntervalMinutes":{{minutes}},"NotificationsEnabled":false}""";
        var original = JsonSerializer.Deserialize<MonitorSettings>(json);
        var migrated = original!.MigrateLegacyIntervals();
        Assert.NotNull(migrated);
        Assert.True(migrated.IsValid());
        Assert.Equal(seconds, migrated.SpeedIntervalSeconds);
        Assert.Equal(30, migrated.ConnectionSeconds);
        Assert.Equal(42, migrated.MinimumMbps);
        Assert.False(migrated.NotificationsEnabled);
        Assert.DoesNotContain("IntervalMinutes", JsonSerializer.Serialize(migrated));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public void RejectsInvalidLegacyIntervals(int minutes) =>
        Assert.Null(new MonitorSettings { LegacyIntervalMinutes = minutes }.MigrateLegacyIntervals());

    [Fact]
    public void CurrentSettingsRemainUnchangedDuringMigration()
    {
        var settings = new MonitorSettings { ConnectionSeconds = 7, SpeedIntervalSeconds = 47 };
        Assert.Equal(settings, settings.MigrateLegacyIntervals());
    }
}
