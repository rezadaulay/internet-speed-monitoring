using InternetMonitor.Core;

namespace InternetMonitor.Windows;

internal sealed class SettingsForm : Form
{
    private readonly NumericUpDown threshold = new()
    {
        DecimalPlaces = 1, Minimum = 0.1m, Maximum = 10000m, Increment = 1m,
        Width = 120, AccessibleName = "Minimum download speed (Mbps)"
    };
    private readonly NumericUpDown connection = CreateIntervalInput("Connection check interval in seconds");
    private readonly NumericUpDown interval = CreateIntervalInput("Speed test interval in seconds");
    private readonly CheckBox notifications = new() { Text = "Show Windows notifications", AutoSize = true };
    private readonly CheckBox sound = new() { Text = "Play notification sound", AutoSize = true };
    private readonly CheckBox startup = new() { Text = "Start when I sign in to Windows", AutoSize = true };
    private readonly Label estimate = new() { AutoSize = true, MaximumSize = new Size(480, 0) };

    private static NumericUpDown CreateIntervalInput(string name) => new()
    {
        Minimum = MonitorSettings.MinimumIntervalSeconds,
        Maximum = MonitorSettings.MaximumIntervalSeconds,
        Increment = 1, Width = 120, AccessibleName = name
    };

    public MonitorSettings Settings { get; private set; }

    public SettingsForm(MonitorSettings settings, bool firstRun)
    {
        Settings = settings;
        Text = firstRun ? "Internet Monitor | Setup" : "Internet Monitor | Settings";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.Sizable;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(560, 410);
        MinimumSize = new Size(410, 290);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(20)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        var header = new FlowLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown, WrapContents = false
        };
        header.Controls.Add(Ui.Heading("Monitoring settings"));
        header.Controls.Add(Ui.Description("Set when to alert you about a slow connection."));
        root.Controls.Add(header, 0, 0);

        // The content can scroll on small screens. Actions remain outside this panel.
        var content = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        root.Controls.Add(content, 0, 1);
        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2, RowCount = 0, GrowStyle = TableLayoutPanelGrowStyle.AddRows
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32));
        content.Controls.Add(fields);

        threshold.Value = settings.MinimumMbps;
        connection.Value = settings.ConnectionSeconds;
        interval.Value = settings.SpeedIntervalSeconds;
        AddField("Minimum download speed (Mbps)", threshold);
        AddField("Connection check interval (seconds)", connection);
        AddField("Speed test interval (seconds)", interval);

        var options = new FlowLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Margin = new Padding(0, 10, 0, 4)
        };
        notifications.Checked = settings.NotificationsEnabled;
        sound.Checked = settings.NotificationSoundEnabled;
        startup.Checked = settings.StartWithWindows;
        sound.Enabled = notifications.Checked;
        notifications.CheckedChanged += (_, _) => sound.Enabled = notifications.Checked;
        options.Controls.Add(notifications);
        options.Controls.Add(sound);
        options.Controls.Add(startup);
        AddFullWidth(options);
        AddFullWidth(estimate);
        interval.ValueChanged += (_, _) => UpdateEstimate();
        UpdateEstimate();

        var footer = new FlowLayoutPanel
        {
            AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false, Margin = new Padding(0, 12, 0, 0)
        };
        var save = new Button { Text = firstRun ? "Start monitoring" : "Save", AutoSize = true };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        save.Click += (_, _) => SaveSettings();
        footer.Controls.Add(save);
        footer.Controls.Add(cancel);
        root.Controls.Add(footer, 0, 2);
        AcceptButton = save;
        CancelButton = cancel;

        void AddField(string label, Control input)
        {
            int row = fields.RowCount++;
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.Controls.Add(new Label
            {
                Text = label, AutoSize = true, Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 8, 6)
            }, 0, row);
            input.Anchor = AnchorStyles.Left;
            input.Margin = new Padding(0, 4, 0, 4);
            fields.Controls.Add(input, 1, row);
        }

        void AddFullWidth(Control control)
        {
            int row = fields.RowCount++;
            fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.Controls.Add(control, 0, row);
            fields.SetColumnSpan(control, 2);
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        var area = Screen.FromControl(this).WorkingArea;
        Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
    }

    private void UpdateEstimate() => estimate.Text =
        $"Each speed test downloads 4 MB. At this interval, that is about {4.0 * 86400 / (double)interval.Value:N0} MB per day if left running.";

    private void SaveSettings()
    {
        connection.Validate();
        interval.Validate();
        threshold.Validate();
        var updated = new MonitorSettings
        {
            MinimumMbps = threshold.Value, ConnectionSeconds = (int)connection.Value,
            SpeedIntervalSeconds = (int)interval.Value, NotificationsEnabled = notifications.Checked,
            NotificationSoundEnabled = sound.Checked, StartWithWindows = startup.Checked
        };
        try
        {
            SettingsStore.Save(updated);
            Settings = updated;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            MessageBox.Show(this, $"Could not save settings. Check your Windows permissions and try again.\n{ex.Message}",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
