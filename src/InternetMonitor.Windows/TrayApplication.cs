using InternetMonitor.Core;
using Microsoft.Win32;

namespace InternetMonitor.Windows;

internal sealed class TrayApplication : ApplicationContext
{
    private readonly NotifyIcon tray = new();
    private readonly ContextMenuStrip menu = new();
    private readonly ToolStripMenuItem statusItem = new("Status");
    private readonly System.Windows.Forms.Timer startTimer = new() { Interval = 1 };
    private readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false })
    { Timeout = Timeout.InfiniteTimeSpan };
    private readonly Icon checkingIcon = TrayIcons.Load("checking");
    private readonly Icon goodIcon = TrayIcons.Load("good");
    private readonly Icon slowIcon = TrayIcons.Load("slow");
    private readonly Icon offlineIcon = TrayIcons.Load("offline");
    private readonly NotificationSound notificationSound = new();
    private readonly HistoryStore history = new();
    private MonitorSettings settings = new();
    private MonitorSession? session;
    private StatusForm? statusForm;
    private DateTimeOffset? measured;
    private SynchronizationContext? uiContext;
    private bool stopping;

    public TrayApplication()
    {
        AddMenu("Status", () => ShowStatus());
        AddMenu("Test Now", () => ShowStatus(runTest: true));
        AddMenu("Settings", OpenSettings);
        AddMenu("History", () => new HistoryForm(history).Show());
        AddMenu("Help", () => new HelpForm().Show());
        menu.Items.Add(new ToolStripSeparator());
        AddMenu("Exit", Stop);
        tray.ContextMenuStrip = menu;
        tray.Icon = checkingIcon;
        tray.Text = "Internet Monitor | Checking";
        tray.DoubleClick += (_, _) => ShowStatus();
        startTimer.Tick += (_, _) =>
        {
            startTimer.Stop();
            uiContext = SynchronizationContext.Current;
            SystemEvents.PowerModeChanged += OnPowerModeChanged;
            RestartSession();
        };
    }

    private void AddMenu(string title, Action action)
    {
        var item = title == "Status" ? statusItem : new ToolStripMenuItem(title);
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    public bool Initialize()
    {
        var saved = SettingsStore.Load();
        if (saved is null)
        {
            using var form = new SettingsForm(new MonitorSettings(), firstRun: true);
            if (form.ShowDialog() != DialogResult.OK) return false;
            saved = form.Settings;
        }
        settings = saved;
        tray.Visible = true;
        startTimer.Start();
        return true;
    }

    private void RestartSession()
    {
        if (stopping) return;
        session?.Stop();
        measured = null;
        var next = new MonitorSession(settings, client, OnUpdate);
        session = next;
        UpdateDisplay(MonitorState.Checking, null);
        next.Start();
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
            uiContext?.Post(_ => RestartSession(), null);
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(settings, firstRun: false);
        if (form.ShowDialog() != DialogResult.OK) return;
        settings = form.Settings;
        RestartSession();
    }

    private void ShowStatus(bool runTest = false)
    {
        if (statusForm is null || statusForm.IsDisposed)
        {
            statusForm = new StatusForm(RunManualTestAsync);
            statusForm.FormClosed += (_, _) => statusForm = null;
        }
        statusForm.UpdateStatus(session?.State ?? MonitorState.Checking, session?.Speed, measured);
        if (!statusForm.Visible) statusForm.Show();
        statusForm.Activate();
        if (runTest) statusForm.StartTest();
    }

    private Task<SpeedTestResult> RunManualTestAsync(CancellationToken cancellationToken) =>
        session?.RunManualTestAsync(cancellationToken) ??
        Task.FromException<SpeedTestResult>(new InvalidOperationException("Monitoring has not started."));

    private void OnUpdate(MonitorState state, double? speed, bool speedMeasured, string? notification)
    {
        if (stopping) return;
        if (speedMeasured) measured = DateTimeOffset.Now;
        if (speedMeasured || state is MonitorState.Offline or MonitorState.TestUnavailable ||
            notification == "recovered")
            history.Add(new HistoryEntry(DateTimeOffset.Now, state, speed));
        UpdateDisplay(state, speed);
        if (!settings.NotificationsEnabled || notification is null) return;
        string title = notification == "recovered" ? "Connection recovered" :
            state == MonitorState.Offline ? "Connection check failed" : "Internet speed is low";
        string message = notification == "recovered" ? $"Download speed is back to {speed:F1} Mbps." :
            state == MonitorState.Offline ? "Two checks failed. Check your network connection." :
            $"Download is {speed:F1} Mbps, below your {settings.MinimumMbps} Mbps limit.";
        tray.ShowBalloonTip(5000, title, message,
            notification == "recovered" ? ToolTipIcon.Info : ToolTipIcon.Warning);
        if (settings.NotificationSoundEnabled) notificationSound.Play();
    }

    private void UpdateDisplay(MonitorState state, double? speed)
    {
        tray.Icon = state switch
        {
            MonitorState.Good => goodIcon, MonitorState.Slow => slowIcon,
            MonitorState.Offline => offlineIcon, _ => checkingIcon
        };
        string text = $"Internet Monitor | {Ui.StateName(state)}" +
            (speed.HasValue ? $" | {speed.Value:F1} Mbps" : "");
        tray.Text = text.Length > 63 ? text[..63] : text;
        statusForm?.UpdateStatus(state, speed, measured);
    }

    private void Stop()
    {
        if (stopping) return;
        stopping = true;
        session?.Stop();
        tray.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            stopping = true;
            SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            session?.Stop();
            statusForm?.Dispose();
            startTimer.Dispose();
            tray.Dispose();
            menu.Dispose();
            client.Dispose();
            notificationSound.Dispose();
            checkingIcon.Dispose();
            goodIcon.Dispose();
            slowIcon.Dispose();
            offlineIcon.Dispose();
        }
        base.Dispose(disposing);
    }
}
