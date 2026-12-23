using InternetMonitor.Core;

namespace InternetMonitor.Windows;

internal sealed class SettingsForm : Form
{
    private readonly NumericUpDown threshold = new() { DecimalPlaces = 1, Minimum = 0.1m, Maximum = 10000m, Increment = 1m, Width = 150 };
    private readonly ComboBox connection = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    private readonly ComboBox interval = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    private readonly CheckBox notifications = new() { Text = "Show Windows notifications", AutoSize = true };
    private readonly CheckBox startup = new() { Text = "Start when I sign in to Windows", AutoSize = true };
    private readonly Label estimate = new() { AutoSize = true, MaximumSize = new Size(430, 0) };
    private static readonly int[] Seconds = [15, 30, 60];
    private static readonly int[] Minutes = [2, 5, 10, 15];
    public MonitorSettings Settings { get; private set; }

    public SettingsForm(MonitorSettings settings, bool firstRun)
    {
        Settings = settings;
        Text = firstRun ? "Internet Monitor | Setup" : "Internet Monitor | Settings";
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(490, 442);
        Padding = new Padding(22);
        var layout = Ui.Stack(this);
        layout.Controls.Add(Ui.Heading("Monitoring settings"));
        layout.Controls.Add(Ui.Description("Set when to alert you about a slow connection."));
        layout.Controls.Add(Ui.Label("Minimum download speed (Mbps)"));
        threshold.Value = settings.MinimumMbps;
        layout.Controls.Add(threshold);
        layout.Controls.Add(Ui.Label("Check connection every"));
        foreach (int value in Seconds) connection.Items.Add($"{value} seconds");
        connection.SelectedIndex = Array.IndexOf(Seconds, settings.ConnectionSeconds);
        layout.Controls.Add(connection);
        layout.Controls.Add(Ui.Label("Test download speed every"));
        foreach (int value in Minutes) interval.Items.Add($"{value} minutes");
        interval.SelectedIndex = Array.IndexOf(Minutes, settings.IntervalMinutes);
        layout.Controls.Add(interval);
        notifications.Checked = settings.NotificationsEnabled;
        startup.Checked = settings.StartWithWindows;
        layout.Controls.Add(notifications);
        layout.Controls.Add(startup);
        layout.Controls.Add(estimate);
        interval.SelectedIndexChanged += (_, _) => UpdateEstimate();
        UpdateEstimate();
        var buttons = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 8, 0, 0) };
        var save = new Button { Text = firstRun ? "Start monitoring" : "Save", AutoSize = true };
        var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
        save.Click += (_, _) => SaveSettings();
        buttons.Controls.Add(save);
        buttons.Controls.Add(cancel);
        layout.Controls.Add(buttons);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private int SelectedMinutes => Minutes[Math.Max(0, interval.SelectedIndex)];
    private void UpdateEstimate() => estimate.Text =
        $"Each speed test downloads 4 MB. At this interval, that is about {4.0 * 1440 / SelectedMinutes:N0} MB per day if left running.";
    private void SaveSettings()
    {
        var updated = new MonitorSettings
        {
            MinimumMbps = threshold.Value, ConnectionSeconds = Seconds[Math.Max(0, connection.SelectedIndex)],
            IntervalMinutes = SelectedMinutes, NotificationsEnabled = notifications.Checked,
            StartWithWindows = startup.Checked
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
