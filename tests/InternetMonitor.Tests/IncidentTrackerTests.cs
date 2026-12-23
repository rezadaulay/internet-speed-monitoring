using InternetMonitor.Core;

namespace InternetMonitor.Tests;

public class IncidentTrackerTests
{
    [Fact]
    public void SlowConnectionAlertsOnceUntilRecovery()
    {
        var tracker = new IncidentTracker();
        Assert.Equal(IncidentNotification.None, tracker.Observe(MonitorState.Good));
        Assert.Equal(IncidentNotification.Problem, tracker.Observe(MonitorState.Slow));
        Assert.Equal(IncidentNotification.None, tracker.Observe(MonitorState.Slow));
        Assert.Equal(IncidentNotification.Recovered, tracker.Observe(MonitorState.Good));
        Assert.Equal(IncidentNotification.None, tracker.Observe(MonitorState.Good));
        Assert.Equal(IncidentNotification.Problem, tracker.Observe(MonitorState.Slow));
    }

    [Fact]
    public void OfflineDuringSlowPeriodDoesNotSpamNotifications()
    {
        var tracker = new IncidentTracker();
        Assert.Equal(IncidentNotification.Problem, tracker.Observe(MonitorState.Slow));
        Assert.Equal(IncidentNotification.None, tracker.Observe(MonitorState.Offline));
        Assert.Equal(IncidentNotification.None, tracker.Observe(MonitorState.Checking));
        Assert.Equal(IncidentNotification.None, tracker.Observe(MonitorState.TestUnavailable));
        Assert.Equal(IncidentNotification.Recovered, tracker.Observe(MonitorState.Good));
    }

    [Fact]
    public void FailedTestAloneDoesNotClaimInternetIsOfflineOrRecovered()
    {
        var tracker = new IncidentTracker();
        Assert.Equal(IncidentNotification.None, tracker.Observe(MonitorState.TestUnavailable));
        Assert.Equal(IncidentNotification.Problem, tracker.Observe(MonitorState.Offline));
        Assert.Equal(IncidentNotification.None, tracker.Observe(MonitorState.TestUnavailable));
        Assert.Equal(IncidentNotification.Recovered, tracker.Observe(MonitorState.Good));
    }
}
