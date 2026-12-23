using System.Text.Json;
using InternetMonitor.Core;
using Microsoft.Win32;

namespace InternetMonitor.Windows;

internal static class SettingsStore
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "InternetMonitor";
    private static string DirectoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InternetMonitor");
    private static string FilePath => Path.Combine(DirectoryPath, "settings.json");

    public static MonitorSettings? Load()
    {
        if (!File.Exists(FilePath)) return null;
        try
        {
            var settings = JsonSerializer.Deserialize<MonitorSettings>(File.ReadAllText(FilePath));
            return settings?.IsValid() == true ? settings : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public static void Save(MonitorSettings settings)
    {
        if (!settings.IsValid()) throw new ArgumentException("Settings are invalid.");
        Directory.CreateDirectory(DirectoryPath);
        string temporary = FilePath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true)
                ?? throw new IOException("Could not open Windows startup settings.");
            object? previous = key.GetValue(RunName);
            try
            {
                if (settings.StartWithWindows)
                {
                    string path = Environment.ProcessPath ?? throw new IOException("Could not locate the application.");
                    if (Path.GetFileNameWithoutExtension(path).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Startup requires a published Windows executable.");
                    key.SetValue(RunName, $"\"{path}\"", RegistryValueKind.String);
                }
                else key.DeleteValue(RunName, throwOnMissingValue: false);

                File.Move(temporary, FilePath, overwrite: true);
            }
            catch
            {
                if (previous is null) key.DeleteValue(RunName, throwOnMissingValue: false);
                else key.SetValue(RunName, previous);
                throw;
            }
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
