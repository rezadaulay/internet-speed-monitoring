namespace InternetMonitor.Windows;

internal static class TrayIcons
{
    public static Icon Load(string state)
    {
        string resource = $"InternetMonitor.Windows.Assets.tray-{state}.ico";
        using var stream = typeof(TrayIcons).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing tray icon: {state}");
        using var icon = new Icon(stream, SystemInformation.SmallIconSize);
        return (Icon)icon.Clone();
    }
}
