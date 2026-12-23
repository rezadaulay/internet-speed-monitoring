using System.Text.Json;
using InternetMonitor.Core;

namespace InternetMonitor.Tests;

public class ScenarioTests
{
    [Fact]
    public void UnstableWifiDoesNotGoOfflineUntilTwoChecksFailInARow()
    {
        var state = new MonitorStateTracker(30);
        state.ObserveSpeed(80);
        foreach (bool result in new[] { false, true, false, true, false })
        {
            state.ObserveConnection(result);
            Assert.Equal(MonitorState.Good, state.State);
        }
        state.ObserveConnection(false);
        Assert.Equal(MonitorState.Offline, state.State);
    }

    [Fact]
    public void OfficeOutageThenSlowRecoveryKeepsIncidentOpenUntilSpeedIsGood()
    {
        var state = new MonitorStateTracker(30);
        var alerts = new IncidentTracker();
        state.ObserveSpeed(70);
        state.ObserveConnection(false);
        state.ObserveConnection(false);
        Assert.Equal(IncidentNotification.Problem, alerts.Observe(state.State));
        state.ObserveConnection(true);
        Assert.Equal(IncidentNotification.None, alerts.Observe(state.State));
        state.ObserveSpeed(12);
        Assert.Equal(IncidentNotification.None, alerts.Observe(state.State));
        state.ObserveSpeed(31);
        Assert.Equal(IncidentNotification.Recovered, alerts.Observe(state.State));
    }

    [Fact]
    public void SpeedFluctuationAroundThresholdStartsSeparateIncidents()
    {
        var state = new MonitorStateTracker(30);
        var alerts = new IncidentTracker();
        state.ObserveSpeed(29.9);
        Assert.Equal(IncidentNotification.Problem, alerts.Observe(state.State));
        state.ObserveSpeed(30);
        Assert.Equal(IncidentNotification.Recovered, alerts.Observe(state.State));
        state.ObserveSpeed(29.9);
        Assert.Equal(IncidentNotification.Problem, alerts.Observe(state.State));
    }

    [Fact]
    public void ProviderFailureDoesNotClaimRecoveryFromAnExistingIncident()
    {
        var state = new MonitorStateTracker(30);
        var alerts = new IncidentTracker();
        state.ObserveSpeed(15);
        Assert.Equal(IncidentNotification.Problem, alerts.Observe(state.State));
        state.ObserveSpeedFailure();
        Assert.Equal(IncidentNotification.None, alerts.Observe(state.State));
        state.ObserveSpeed(20);
        Assert.Equal(IncidentNotification.None, alerts.Observe(state.State));
        state.ObserveSpeed(40);
        Assert.Equal(IncidentNotification.Recovered, alerts.Observe(state.State));
    }

    [Fact]
    public void UserSettingsSurviveJsonRoundTrip()
    {
        var settings = new MonitorSettings
        {
            MinimumMbps = 12.5m, ConnectionSeconds = 30, SpeedIntervalSeconds = 600,
            NotificationsEnabled = false, StartWithWindows = false
        };
        var restored = JsonSerializer.Deserialize<MonitorSettings>(JsonSerializer.Serialize(settings));
        Assert.Equal(settings, restored);
        Assert.True(restored!.IsValid());
    }

    [Fact]
    public void CorruptOrUnsupportedSettingsAreRejected()
    {
        var settings = JsonSerializer.Deserialize<MonitorSettings>(
            """{"MinimumMbps":-5,"ConnectionSeconds":1,"IntervalMinutes":0}""");
        Assert.False(settings!.IsValid());
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<MonitorSettings>("{"));
    }
}
