namespace InternetMonitor.Windows;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var instance = new Mutex(true, @"Local\InternetMonitor.Tray", out bool created);
        if (!created)
        {
            MessageBox.Show("Internet Monitor is already running in the system tray.", "Internet Monitor",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        using var context = new TrayApplication();
        if (context.Initialize())
            Application.Run(context);
    }
}
