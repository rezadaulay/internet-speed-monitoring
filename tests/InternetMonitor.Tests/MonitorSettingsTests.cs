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
        Assert.Equal(5, settings.IntervalMinutes);
        Assert.True(settings.NotificationsEnabled);
        Assert.True(settings.StartWithWindows);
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
    [InlineData(15, true)]
    [InlineData(30, true)]
    [InlineData(60, true)]
    [InlineData(0, false)]
    [InlineData(14, false)]
    [InlineData(120, false)]
    public void ConnectionIntervalMustBeSupported(int seconds, bool valid) =>
        Assert.Equal(valid, new MonitorSettings { ConnectionSeconds = seconds }.IsValid());

    [Theory]
    [InlineData(2, true, 2880)]
    [InlineData(5, true, 1152)]
    [InlineData(10, true, 576)]
    [InlineData(15, true, 384)]
    [InlineData(1, false, 5760)]
    public void SpeedIntervalAndDailyDataEstimate(int minutes, bool valid, double megabytes)
    {
        var settings = new MonitorSettings { IntervalMinutes = minutes };
        Assert.Equal(valid, settings.IsValid());
        Assert.Equal(megabytes, settings.EstimatedMegabytesPerDay);
    }
}
