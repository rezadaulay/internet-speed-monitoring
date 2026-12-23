using System.Globalization;
using System.Text.Json;
using InternetMonitor.Core;

namespace InternetMonitor.Windows;

internal sealed class HistoryStore
{
    private static string Root => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InternetMonitor");
    private static string DailyDirectory => Path.Combine(Root, "history");
    private static string LegacyPath => Path.Combine(Root, "history.json");
    private readonly List<HistoryEntry> entries = [];
    private readonly List<HistoryEntry> legacyEntries = [];
    private DateTimeOffset nextPrune = DateTimeOffset.MinValue;

    public HistoryStore()
    {
        try
        {
            if (File.Exists(LegacyPath))
                legacyEntries.AddRange(JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(LegacyPath)) ?? []);
            entries.AddRange(legacyEntries);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { }

        try
        {
            if (Directory.Exists(DailyDirectory))
            {
                foreach (string path in Directory.EnumerateFiles(DailyDirectory, "*.jsonl"))
                {
                    try
                    {
                        foreach (string line in File.ReadLines(path))
                        {
                            try
                            {
                                var entry = JsonSerializer.Deserialize<HistoryEntry>(line);
                                if (entry is not null) entries.Add(entry);
                            }
                            catch (JsonException) { } // An interrupted write may leave an incomplete line.
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Prune(DateTimeOffset.UtcNow);
    }

    private void Prune(DateTimeOffset now)
    {
        if (now < nextPrune) return;
        nextPrune = now.AddMinutes(1);
        var cutoff = HistoryQuery.Cutoff(HistoryRange.Month1, now);
        entries.RemoveAll(e => e.Time < cutoff);
        int removed = legacyEntries.RemoveAll(e => e.Time < cutoff);
        try
        {
            if (removed > 0 && File.Exists(LegacyPath))
            {
                string temp = LegacyPath + ".tmp";
                File.WriteAllText(temp, JsonSerializer.Serialize(legacyEntries));
                File.Move(temp, LegacyPath, overwrite: true);
            }
            if (!Directory.Exists(DailyDirectory)) return;
            foreach (string path in Directory.EnumerateFiles(DailyDirectory, "*.jsonl"))
            {
                if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path), "yyyy-MM-dd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) &&
                    day.Date < cutoff.UtcDateTime.Date)
                    File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public void Add(HistoryEntry entry)
    {
        entries.Add(entry);
        Prune(DateTimeOffset.UtcNow);
        try
        {
            Directory.CreateDirectory(DailyDirectory);
            string path = Path.Combine(DailyDirectory, entry.Time.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".jsonl");
            File.AppendAllText(path, JsonSerializer.Serialize(entry) + Environment.NewLine);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public HistoryEntry[] GetEntries(HistoryRange range, DateTimeOffset now)
    {
        Prune(now);
        return HistoryQuery.Filter(entries, range, now);
    }

    public static void Export(string path, IEnumerable<HistoryEntry> filtered)
    {
        using var writer = new StreamWriter(path, false, new System.Text.UTF8Encoding(true));
        writer.WriteLine("Time,Status,Download Mbps");
        foreach (var entry in filtered)
            writer.WriteLine($"{entry.Time:O},{Ui.StateName(entry.State)},{entry.DownloadMbps?.ToString("F1", CultureInfo.InvariantCulture)}");
    }
}
