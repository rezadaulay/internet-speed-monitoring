namespace InternetMonitor.Core;

public sealed record MonitorSettings
{
    public const int MinimumIntervalSeconds = 5;
    // SemaphoreSlim timeouts are limited to Int32.MaxValue milliseconds.
    public const int MaximumIntervalSeconds = int.MaxValue / 1000;

    public decimal MinimumMbps { get; init; } = 30m;
    public int ConnectionSeconds { get; init; } = 15;
    public int SpeedIntervalSeconds { get; init; } = 300;
    public bool NotificationsEnabled { get; init; } = true;
    public bool NotificationSoundEnabled { get; init; } = true;
    public bool StartWithWindows { get; init; } = true;

    [System.Text.Json.Serialization.JsonPropertyName("IntervalMinutes")]
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? LegacyIntervalMinutes { get; init; }

    public bool IsValid() =>
        MinimumMbps is >= 0.1m and <= 10000m &&
        ConnectionSeconds is >= MinimumIntervalSeconds and <= MaximumIntervalSeconds &&
        SpeedIntervalSeconds is >= MinimumIntervalSeconds and <= MaximumIntervalSeconds &&
        LegacyIntervalMinutes is null;

    public MonitorSettings? MigrateLegacyIntervals()
    {
        if (LegacyIntervalMinutes is null) return IsValid() ? this : null;
        if (LegacyIntervalMinutes < 1 || LegacyIntervalMinutes > MaximumIntervalSeconds / 60) return null;
        var migrated = this with { SpeedIntervalSeconds = LegacyIntervalMinutes.Value * 60, LegacyIntervalMinutes = null };
        return migrated.IsValid() ? migrated : null;
    }

    public double EstimatedMegabytesPerDay => 4.0 * 86400 / SpeedIntervalSeconds;
}

public enum MonitorState { Checking, Good, Slow, Offline, TestUnavailable }

public sealed class MonitorStateTracker
{
    private int failures;
    private bool offline;
    private double? speed;
    private bool testFailed;

    public MonitorState State => offline ? MonitorState.Offline :
        testFailed ? MonitorState.TestUnavailable :
        speed is null ? MonitorState.Checking :
        speed < (double)MinimumMbps ? MonitorState.Slow : MonitorState.Good;

    public decimal MinimumMbps { get; }
    public MonitorStateTracker(decimal minimumMbps)
    {
        if (minimumMbps <= 0) throw new ArgumentOutOfRangeException(nameof(minimumMbps));
        MinimumMbps = minimumMbps;
    }

    public void ObserveConnection(bool success)
    {
        if (success) { failures = 0; offline = false; }
        else if (++failures >= 2)
        {
            failures = 2;
            offline = true;
            speed = null;
            testFailed = false;
        }
    }

    public void ObserveSpeed(double mbps)
    {
        if (!double.IsFinite(mbps) || mbps < 0) throw new ArgumentOutOfRangeException(nameof(mbps));
        speed = mbps;
        testFailed = false;
    }

    public void ObserveSpeedFailure() { speed = null; testFailed = true; }
}

public sealed record HistoryEntry(DateTimeOffset Time, MonitorState State, double? DownloadMbps);

public enum IncidentNotification { None, Problem, Recovered }

public sealed class IncidentTracker
{
    private bool active;

    public IncidentNotification Observe(MonitorState state)
    {
        if (state is MonitorState.Slow or MonitorState.Offline)
        {
            if (active) return IncidentNotification.None;
            active = true;
            return IncidentNotification.Problem;
        }

        if (state == MonitorState.Good && active)
        {
            active = false;
            return IncidentNotification.Recovered;
        }

        return IncidentNotification.None;
    }
}
