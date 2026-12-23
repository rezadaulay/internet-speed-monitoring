using InternetMonitor.Core;

namespace InternetMonitor.Tests;

public class MonitorStateTrackerTests
{
    [Fact]
    public void NewSessionWaitsForFirstSpeedMeasurement()
    {
        var tracker = new MonitorStateTracker(30);
        tracker.ObserveConnection(true);
        Assert.Equal(MonitorState.Checking, tracker.State);
    }

    [Theory]
    [InlineData(0, MonitorState.Slow)]
    [InlineData(29.9, MonitorState.Slow)]
    [InlineData(30, MonitorState.Good)]
    [InlineData(30.1, MonitorState.Good)]
    [InlineData(1000, MonitorState.Good)]
    public void ClassifiesDownloadAgainstThreshold(double speed, MonitorState expected)
    {
        var tracker = new MonitorStateTracker(30);
        tracker.ObserveConnection(true);
        tracker.ObserveSpeed(speed);
        Assert.Equal(expected, tracker.State);
    }

    [Fact]
    public void OneDroppedCheckDoesNotInterruptAnExistingResult()
    {
        var tracker = new MonitorStateTracker(30);
        tracker.ObserveSpeed(50);
        tracker.ObserveConnection(false);
        Assert.Equal(MonitorState.Good, tracker.State);
    }

    [Fact]
    public void SuccessfulCheckResetsFailureCount()
    {
        var tracker = new MonitorStateTracker(30);
        tracker.ObserveSpeed(50);
        tracker.ObserveConnection(false);
        tracker.ObserveConnection(true);
        tracker.ObserveConnection(false);
        Assert.Equal(MonitorState.Good, tracker.State);
    }

    [Fact]
    public void TwoConsecutiveFailuresInvalidateSpeedAndRecoveryNeedsFreshMeasurement()
    {
        var tracker = new MonitorStateTracker(30);
        tracker.ObserveSpeed(50);
        tracker.ObserveConnection(false);
        tracker.ObserveConnection(false);
        Assert.Equal(MonitorState.Offline, tracker.State);
        tracker.ObserveConnection(false);
        Assert.Equal(MonitorState.Offline, tracker.State);
        tracker.ObserveConnection(true);
        Assert.Equal(MonitorState.Checking, tracker.State);
        tracker.ObserveSpeed(20);
        Assert.Equal(MonitorState.Slow, tracker.State);
        tracker.ObserveSpeed(35);
        Assert.Equal(MonitorState.Good, tracker.State);
    }

    [Fact]
    public void SpeedTestFailureIsDistinctFromOfflineAndCanRecover()
    {
        var tracker = new MonitorStateTracker(30);
        tracker.ObserveConnection(true);
        tracker.ObserveSpeed(50);
        tracker.ObserveSpeedFailure();
        Assert.Equal(MonitorState.TestUnavailable, tracker.State);
        tracker.ObserveConnection(true);
        Assert.Equal(MonitorState.TestUnavailable, tracker.State);
        tracker.ObserveSpeed(40);
        Assert.Equal(MonitorState.Good, tracker.State);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void RejectsInvalidSpeed(double speed)
    {
        var tracker = new MonitorStateTracker(30);
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.ObserveSpeed(speed));
        Assert.Equal(MonitorState.Checking, tracker.State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RejectsNonPositiveThreshold(int threshold) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new MonitorStateTracker(threshold));
}
