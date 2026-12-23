using System.Text.Json;
using InternetMonitor.Core;

namespace InternetMonitor.Windows;

internal sealed class HistoryStore
{
    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InternetMonitor", "history.json");
    private readonly List<HistoryEntry> entries = [];
    public IReadOnlyList<HistoryEntry> Entries { get { Prune(); return entries; } }

    public HistoryStore()
    {
        try
        {
            if (File.Exists(FilePath))
                entries.AddRange(JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(FilePath)) ?? []);
            Prune();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }
    }

    private void Prune() => entries.RemoveAll(e => e.Time < DateTimeOffset.Now.AddDays(-7));

    public void Add(HistoryEntry entry)
    {
        entries.Add(entry);
        Prune();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(entries));
            File.Move(temp, FilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Export(string path)
    {
        Prune();
        using var writer = new StreamWriter(path, false, new System.Text.UTF8Encoding(true));
        writer.WriteLine("Time,Status,Download Mbps");
        foreach (var entry in entries)
            writer.WriteLine($"{entry.Time:O},{Ui.StateName(entry.State)},{entry.DownloadMbps?.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)}");
    }
}
