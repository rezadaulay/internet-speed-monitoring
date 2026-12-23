using InternetMonitor.Core;

namespace InternetMonitor.Windows;

// Created and run on the Windows Forms message loop. Callbacks also run on that loop.
internal sealed class MonitorSession
{
    private readonly MonitorSettings settings;
    private readonly CloudflareProbe probe;
    private readonly MonitorStateTracker tracker;
    private readonly CancellationTokenSource lifetime = new();
    private readonly SemaphoreSlim speedWake = new(0, 1);
    private readonly Action<MonitorState, double?, bool, string?> publish;
    private readonly IncidentTracker incidents = new();
    private int connectionVersion;
    private Task? loops;
    private bool stopped;
    public MonitorState State => tracker.State;
    public double? Speed { get; private set; }

    public MonitorSession(MonitorSettings settings, HttpClient client, Action<MonitorState, double?, bool, string?> publish)
    {
        this.settings = settings;
        this.publish = publish;
        probe = new CloudflareProbe(client);
        tracker = new MonitorStateTracker(settings.MinimumMbps);
    }

    public void Start()
    {
        loops = Task.WhenAll(ConnectionLoop(), SpeedLoop());
    }

    public async Task<SpeedTestResult> RunManualTestAsync(CancellationToken cancellationToken)
    {
        if (stopped) throw new OperationCanceledException();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, cancellationToken);
        return await probe.MeasureFullAsync(linked.Token);
    }

    public void Stop()
    {
        if (stopped) return;
        stopped = true;
        lifetime.Cancel();
        _ = (loops ?? Task.CompletedTask).ContinueWith(_ =>
        {
            lifetime.Dispose();
            speedWake.Dispose();
        }, TaskScheduler.Default);
    }

    private static void Wake(SemaphoreSlim signal)
    {
        try { signal.Release(); }
        catch (SemaphoreFullException) { }
    }

    private async Task ConnectionLoop()
    {
        var token = lifetime.Token;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var started = System.Diagnostics.Stopwatch.StartNew();
                bool success;
                try { await probe.CheckReachabilityAsync(token); success = true; }
                catch (Exception ex) when (IsFailure(ex) && !token.IsCancellationRequested) { success = false; }
                token.ThrowIfCancellationRequested();
                var previous = tracker.State;
                tracker.ObserveConnection(success);
                if (tracker.State == MonitorState.Offline && previous != MonitorState.Offline)
                {
                    connectionVersion++;
                    Speed = null;
                }
                if (previous != tracker.State) Publish(false);
                if (previous == MonitorState.Offline && success) Wake(speedWake);
                var remaining = TimeSpan.FromSeconds(settings.ConnectionSeconds) - started.Elapsed;
                if (remaining > TimeSpan.Zero) await Task.Delay(remaining, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private async Task SpeedLoop()
    {
        var token = lifetime.Token;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var started = System.Diagnostics.Stopwatch.StartNew();
                if (tracker.State != MonitorState.Offline)
                {
                    int version = connectionVersion;
                    try
                    {
                        double speed = await probe.MeasureDownloadAsync(token);
                        token.ThrowIfCancellationRequested();
                        if (version == connectionVersion && tracker.State != MonitorState.Offline)
                        {
                            Speed = speed;
                            tracker.ObserveSpeed(speed);
                            Publish(true);
                        }
                    }
                    catch (Exception ex) when (IsFailure(ex) && !token.IsCancellationRequested)
                    {
                        if (version == connectionVersion && tracker.State != MonitorState.Offline)
                        {
                            Speed = null;
                            tracker.ObserveSpeedFailure();
                            Publish(false);
                        }
                    }
                }
                var remaining = TimeSpan.FromSeconds(settings.SpeedIntervalSeconds) - started.Elapsed;
                await speedWake.WaitAsync(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private void Publish(bool measured)
    {
        var state = tracker.State;
        var notification = incidents.Observe(state);
        publish(state, Speed, measured, notification switch
        {
            IncidentNotification.Problem => "alert",
            IncidentNotification.Recovered => "recovered",
            _ => null
        });
    }

    private static bool IsFailure(Exception ex) =>
        ex is HttpRequestException or IOException or OperationCanceledException;
}
