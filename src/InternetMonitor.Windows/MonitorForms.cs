using System.ComponentModel;
using System.Diagnostics;
using InternetMonitor.Core;
using System.Windows.Forms.Automation;

namespace InternetMonitor.Windows;

internal sealed class StatusForm : Form
{
    private readonly Label state = Ui.Heading("Checking");
    private readonly Label speed = Ui.Description("");
    private readonly Label time = Ui.Description("");
    private readonly Label download = new() { Name = "DownloadResult", Text = "—", AccessibleName = "Download: no result", AutoSize = true, Margin = new Padding(0, 8, 0, 3) };
    private readonly Label upload = new() { Name = "UploadResult", Text = "—", AccessibleName = "Upload: no result", AutoSize = true, Margin = new Padding(0, 8, 0, 3) };
    private readonly Label feedback = Ui.Description("Uses about 10 MB per test.");
    private readonly Button test = new() { Name = "TestNow", Text = "Test Now", AutoSize = true, MinimumSize = new Size(94, 30) };
    private readonly Func<CancellationToken, Task<SpeedTestResult>> runTest;
    private CancellationTokenSource? testing;
    private MonitorState currentState = MonitorState.Checking;

    public StatusForm(Func<CancellationToken, Task<SpeedTestResult>> runTest)
    {
        this.runTest = runTest;
        Text = "Internet Monitor | Status";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(460, 330);
        MinimumSize = new Size(320, 230);
        Padding = new Padding(22);
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2,
            Margin = Padding.Empty
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(panel);

        var content = new Panel { Name = "StatusContent", Dock = DockStyle.Fill, AutoScroll = true };
        panel.Controls.Add(content, 0, 0);
        var sections = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, RowCount = 2, Margin = Padding.Empty
        };
        sections.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sections.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        content.Controls.Add(sections);
        void UpdateTextWidth()
        {
            int width = Math.Max(1, content.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8);
            speed.MaximumSize = time.MaximumSize = feedback.MaximumSize = new Size(width, 0);
        }
        content.ClientSizeChanged += (_, _) => UpdateTextWidth();
        UpdateTextWidth();
        feedback.Name = "TestFeedback";
        feedback.LiveSetting = AutomationLiveSetting.Polite;
        feedback.AccessibleName = feedback.Text;

        var status = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            Dock = DockStyle.Fill, Margin = Padding.Empty
        };
        status.Controls.Add(Ui.Label("Connection status"));
        status.Controls.Add(state);
        status.Controls.Add(speed);
        status.Controls.Add(time);
        sections.Controls.Add(status, 0, 0);

        var manual = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true,
            Dock = DockStyle.Fill, Margin = Padding.Empty
        };
        var heading = Ui.Label("Manual speed test");
        heading.Font = new Font(Font, FontStyle.Bold);
        manual.Controls.Add(heading);
        var results = new TableLayoutPanel
        {
            AutoSize = true, ColumnCount = 2, RowCount = 2, Margin = new Padding(0, 0, 0, 6)
        };
        results.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        results.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        results.Controls.Add(Ui.Label("Download"), 0, 0);
        results.Controls.Add(download, 1, 0);
        results.Controls.Add(Ui.Label("Upload"), 0, 1);
        results.Controls.Add(upload, 1, 1);
        manual.Controls.Add(results);
        manual.Controls.Add(feedback);
        sections.Controls.Add(manual, 0, 1);

        var actions = new FlowLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty
        };
        test.Click += (_, _) =>
        {
            if (testing is not null) testing.Cancel();
            else StartTest();
        };
        actions.Controls.Add(test);
        var close = new Button { Name = "CloseStatus", Text = "Close", AutoSize = true, MinimumSize = new Size(80, 30), DialogResult = DialogResult.Cancel };
        close.Click += (_, _) => Close();
        actions.Controls.Add(close);
        panel.Controls.Add(actions, 0, 1);
        CancelButton = close;
        FormClosed += (_, _) => testing?.Cancel();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var area = Screen.FromControl(this).WorkingArea;
        MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
    }

    protected override void OnSystemColorsChanged(EventArgs e)
    {
        base.OnSystemColorsChanged(e);
        if (state is not null) state.ForeColor = Ui.StateColor(currentState);
    }

    public void StartTest()
    {
        if (testing is not null || IsDisposed) return;
        _ = RunTestAsync();
    }

    private async Task RunTestAsync()
    {
        using var cancellation = new CancellationTokenSource();
        testing = cancellation;
        test.Text = "Cancel Test";
        download.Text = upload.Text = "—";
        download.AccessibleName = "Download: no result";
        upload.AccessibleName = "Upload: no result";
        SetFeedback("Testing download and upload…");
        try
        {
            var result = await runTest(cancellation.Token);
            if (IsDisposed) return;
            download.Text = $"{result.DownloadMbps:F1} Mbps";
            upload.Text = $"{result.UploadMbps:F1} Mbps";
            download.AccessibleName = $"Download: {download.Text}";
            upload.AccessibleName = $"Upload: {upload.Text}";
            SetFeedback("Test complete.", $"Test complete. Download {download.Text}. Upload {upload.Text}.");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            if (!IsDisposed) SetFeedback("Test canceled.");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or InvalidOperationException)
        {
            if (!IsDisposed) SetFeedback("Test couldn’t finish. Check your connection and try again.");
        }
        finally
        {
            testing = null;
            if (!IsDisposed) test.Text = "Test Now";
        }
    }

    private void SetFeedback(string text, string? accessibleText = null)
    {
        // Label.LiveSetting raises a UI Automation live-region event when Text changes.
        feedback.AccessibleName = accessibleText ?? text;
        feedback.Text = text;
    }

    public void UpdateStatus(MonitorState value, double? mbps, DateTimeOffset? measured)
    {
        currentState = value;
        state.Text = Ui.StateName(value);
        state.ForeColor = Ui.StateColor(value);
        speed.Text = mbps.HasValue ? $"Current speed  {mbps:F1} Mbps" : "No current speed result.";
        time.Text = value == MonitorState.Offline ? "Connection check failed twice. Check your network." :
            value == MonitorState.TestUnavailable ? "Cloudflare speed test could not complete." :
            measured.HasValue ? $"Last automatic test  {measured.Value:HH:mm:ss}" : "Waiting for a speed test.";
    }
}

internal sealed class HistoryForm : Form
{
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 60_000 };
    private readonly (string Label, HistoryRange Range)[] ranges =
    [
        ("Last 1 hour", HistoryRange.Hour1),
        ("Last 6 hours", HistoryRange.Hours6),
        ("Last 12 hours", HistoryRange.Hours12),
        ("Last 1 day", HistoryRange.Day1),
        ("Last 2 days", HistoryRange.Days2),
        ("Last 7 days", HistoryRange.Week1),
        ("Last 1 month", HistoryRange.Month1)
    ];
    private HistoryEntry[] displayed = [];

    public HistoryForm(HistoryStore store)
    {
        Text = "Internet Monitor | History";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(650, 420);
        Padding = new Padding(18);
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(panel);

        var header = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        header.Controls.Add(Ui.Heading("Monitoring history"));
        header.SetFlowBreak(header.Controls[0], true);
        header.Controls.Add(new Label { Text = "Time range", AutoSize = true, Margin = new Padding(0, 7, 8, 0) });
        var range = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
        foreach (var item in ranges) range.Items.Add(item.Label);
        range.SelectedIndex = 5;
        header.Controls.Add(range);
        panel.Controls.Add(header, 0, 0);

        var grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, RowHeadersVisible = false, VirtualMode = true,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = SystemColors.Window
        };
        grid.Columns.Add("Time", "Time");
        grid.Columns.Add("Status", "Status");
        grid.Columns.Add("Speed", "Download (Mbps)");
        grid.CellValueNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= displayed.Length) return;
            var entry = displayed[e.RowIndex];
            e.Value = e.ColumnIndex switch
            {
                0 => entry.Time.LocalDateTime.ToString("g"),
                1 => Ui.StateName(entry.State),
                2 => entry.DownloadMbps?.ToString("F1") ?? "—",
                _ => ""
            };
        };
        panel.Controls.Add(grid, 0, 1);
        var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        var count = new Label { AutoSize = true, Margin = new Padding(0, 8, 16, 0) };
        footer.Controls.Add(count);
        var refresh = new Button { Text = "Refresh", AutoSize = true };
        footer.Controls.Add(refresh);
        var export = new Button { Text = "Export CSV", AutoSize = true };
        export.Click += (_, _) =>
        {
            var snapshot = displayed;
            using var dialog = new SaveFileDialog { Filter = "CSV files (*.csv)|*.csv", FileName = "internet-monitor-history.csv" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { HistoryStore.Export(dialog.FileName, snapshot); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { MessageBox.Show(this, "Could not export the file. Choose another location.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        };
        footer.Controls.Add(export);
        panel.Controls.Add(footer, 0, 2);

        void RefreshRange()
        {
            displayed = store.GetEntries(ranges[range.SelectedIndex].Range, DateTimeOffset.UtcNow);
            grid.RowCount = displayed.Length;
            grid.Invalidate();
            count.Text = displayed.Length == 0 ? "No records in this range" : $"{displayed.Length:N0} records";
            export.Enabled = displayed.Length > 0;
        }
        refresh.Click += (_, _) =>
        {
            RefreshRange();
            refreshTimer.Stop();
            refreshTimer.Start();
        };
        range.SelectedIndexChanged += (_, _) => RefreshRange();
        refreshTimer.Tick += (_, _) => RefreshRange();
        FormClosed += (_, _) => refreshTimer.Dispose();
        RefreshRange();
        refreshTimer.Start();
    }
}

internal sealed class HelpForm : Form
{
    public HelpForm()
    {
        Text = "Internet Monitor | Help";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(490, 440);
        Padding = new Padding(22);
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(layout);
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true
        };
        layout.Controls.Add(panel, 0, 0);
        panel.Controls.Add(Ui.Heading("Help"));
        AddSection("Read the status", "Good means download speed meets your limit. Slow means it is below the limit. Offline means two connection checks failed. Test unavailable means the speed test could not finish.");
        AddSection("Change your settings", "Open Settings from the system tray to change the minimum speed or enter intervals in seconds. The minimum interval is 5 seconds. Save to apply your changes.");
        AddSection("Run a test", "Open Status and select Test Now to measure download and upload. You can also select Test Now from the tray menu. A manual test uses about 10 MB. Select Cancel Test to stop it.");
        AddSection("Review history", "Open History and select a time range. The view updates every minute. Select Refresh to update it now. Export CSV includes the selected range. History is kept for up to one month.");
        AddSection("If your connection is slow", "Check your network connection. If the issue continues, open History and export a CSV file to share with IT.");
        AddSection("Report an outage to your team", "Check History for times you can confirm. If you want to draft a report in ShiftNib, choose which details to enter in your browser.");
        var shiftNibLink = new LinkLabel
        {
            Text = "Open ShiftNib in your browser", AutoSize = true,
            Margin = new Padding(0, 0, 0, 12), TabStop = true
        };
        shiftNibLink.LinkClicked += (_, _) =>
        {
            const string url = "https://shiftnib.pages.dev/?utm_source=desktop&utm_medium=referral&utm_campaign=pilot";
            try
            {
                using var browser = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
            {
                MessageBox.Show(this, "Could not open your browser. Visit https://shiftnib.pages.dev/ to draft a report.",
                    "Internet Monitor", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        };
        panel.Controls.Add(shiftNibLink);
        var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
        close.Click += (_, _) => Close();
        layout.Controls.Add(close, 0, 1);
        CancelButton = close;

        void AddSection(string title, string body)
        {
            var label = Ui.Label(title);
            label.Font = new Font(Font, FontStyle.Bold);
            panel.Controls.Add(label);
            panel.Controls.Add(Ui.Description(body));
        }
    }
}
