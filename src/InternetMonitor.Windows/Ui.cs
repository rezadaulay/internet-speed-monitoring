using InternetMonitor.Core;

namespace InternetMonitor.Windows;

internal static class Ui
{
    public static FlowLayoutPanel Stack(Form form)
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, AutoScroll = true
        };
        form.Controls.Add(panel);
        return panel;
    }
    public static Label Heading(string text) => new()
    {
        Text = text, Font = new Font(SystemFonts.MessageBoxFont!.FontFamily, 16, FontStyle.Bold),
        AutoSize = true, Margin = new Padding(0, 0, 0, 6)
    };
    public static Label Description(string text) => new()
    {
        Text = text, AutoSize = true, MaximumSize = new Size(430, 0),
        Margin = new Padding(0, 0, 0, 12)
    };
    public static Label Label(string text) => new()
    {
        Text = text, AutoSize = true, Margin = new Padding(0, 8, 0, 3)
    };
    public static string StateName(MonitorState state) => state switch
    {
        MonitorState.TestUnavailable => "Test unavailable",
        _ => state.ToString()
    };
    public static Color StateColor(MonitorState state) => StateColor(state, SystemInformation.HighContrast);

    internal static Color StateColor(MonitorState state, bool highContrast) => highContrast ? SystemColors.ControlText : state switch
    {
        MonitorState.Good => Color.SeaGreen,
        MonitorState.Slow => Color.DarkGoldenrod,
        MonitorState.Offline => Color.Firebrick,
        _ => Color.DimGray
    };
}
