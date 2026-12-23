using InternetMonitor.Core;

namespace InternetMonitor.Windows;

internal sealed class StatusForm : Form
{
    private readonly Label state = Ui.Heading("Checking");
    private readonly Label speed = Ui.Description("Waiting for the first speed test.");
    private readonly Label time = Ui.Description("");
    public StatusForm()
    {
        Text = "Internet Monitor | Status";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(440, 240);
        Padding = new Padding(22);
        var panel = Ui.Stack(this);
        panel.Controls.Add(Ui.Label("Connection status"));
        panel.Controls.Add(state);
        panel.Controls.Add(speed);
        panel.Controls.Add(time);
        var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
        close.Click += (_, _) => Close();
        panel.Controls.Add(close);
        CancelButton = close;
    }
    public void UpdateStatus(MonitorState value, double? mbps, DateTimeOffset? measured)
    {
        state.Text = Ui.StateName(value);
        state.ForeColor = Ui.StateColor(value);
        speed.Text = mbps.HasValue ? $"Download  {mbps:F1} Mbps" : "No current speed result.";
        time.Text = value == MonitorState.Offline ? "Connection check failed twice. Check your network." :
            value == MonitorState.TestUnavailable ? "Cloudflare speed test could not complete." :
            measured.HasValue ? $"Last speed test  {measured.Value:HH:mm:ss}" : "Waiting for a speed test.";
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
        var panel = Ui.Stack(this);
        panel.Controls.Add(Ui.Heading("Help"));
        AddSection("Read the status", "Good means download speed meets your limit. Slow means it is below the limit. Offline means two connection checks failed. Test unavailable means the speed test could not finish.");
        AddSection("Change your settings", "Open Settings from the system tray to change the minimum speed or enter intervals in seconds. The minimum interval is 5 seconds. Save to apply your changes.");
        AddSection("Run a test", "Select Test Now from the tray menu. Hover over the tray icon to see the latest result.");
        AddSection("Review history", "Open History and select a time range. The view updates every minute. Select Refresh to update it now. Export CSV includes the selected range. History is kept for up to one month.");
        AddSection("If your connection is slow", "Check your network connection. If the issue continues, open History and export a CSV file to share with IT.");
        var close = new Button { Text = "Close", AutoSize = true, DialogResult = DialogResult.Cancel };
        close.Click += (_, _) => Close();
        panel.Controls.Add(close);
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
