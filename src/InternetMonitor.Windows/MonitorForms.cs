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
        panel.Controls.Add(Ui.Heading("Monitoring history"), 0, 0);
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false,
            AllowUserToDeleteRows = false, RowHeadersVisible = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = SystemColors.Window
        };
        grid.Columns.Add("Time", "Time");
        grid.Columns.Add("Status", "Status");
        grid.Columns.Add("Speed", "Download (Mbps)");
        foreach (var entry in store.Entries.OrderByDescending(e => e.Time))
            grid.Rows.Add(entry.Time.LocalDateTime.ToString("g"), Ui.StateName(entry.State),
                entry.DownloadMbps?.ToString("F1") ?? "—");
        panel.Controls.Add(grid, 0, 1);
        var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        footer.Controls.Add(new Label { Text = "Last 7 days", AutoSize = true, Margin = new Padding(0, 8, 16, 0) });
        var export = new Button { Text = "Export CSV", AutoSize = true, Enabled = store.Entries.Count > 0 };
        export.Click += (_, _) =>
        {
            using var dialog = new SaveFileDialog { Filter = "CSV files (*.csv)|*.csv", FileName = "internet-monitor-history.csv" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try { store.Export(dialog.FileName); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { MessageBox.Show(this, "Could not export the file. Choose another location.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
        };
        footer.Controls.Add(export);
        panel.Controls.Add(footer, 0, 2);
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
