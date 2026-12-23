namespace InternetMonitor.Core;

public sealed record MonitorSettings
{
    public decimal MinimumMbps { get; init; } = 30m;
    public int ConnectionSeconds { get; init; } = 15;
    public int IntervalMinutes { get; init; } = 5;
    public bool NotificationsEnabled { get; init; } = true;
    public bool StartWithWindows { get; init; } = true;

    public bool IsValid() =>
        MinimumMbps is >= 0.1m and <= 10000m &&
        ConnectionSeconds is 15 or 30 or 60 &&
        IntervalMinutes is 2 or 5 or 10 or 15;

    public double EstimatedMegabytesPerDay => 4.0 * 1440 / IntervalMinutes;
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
