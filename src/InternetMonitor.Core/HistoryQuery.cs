namespace InternetMonitor.Core;

public enum HistoryRange { Hour1, Hours6, Hours12, Day1, Days2, Week1, Month1 }

public static class HistoryQuery
{
    public static DateTimeOffset Cutoff(HistoryRange range, DateTimeOffset now)
    {
        var utc = now.ToUniversalTime();
        return range switch
        {
            HistoryRange.Hour1 => utc.AddHours(-1),
            HistoryRange.Hours6 => utc.AddHours(-6),
            HistoryRange.Hours12 => utc.AddHours(-12),
            HistoryRange.Day1 => utc.AddDays(-1),
            HistoryRange.Days2 => utc.AddDays(-2),
            HistoryRange.Week1 => utc.AddDays(-7),
            HistoryRange.Month1 => utc.AddMonths(-1),
            _ => throw new ArgumentOutOfRangeException(nameof(range))
        };
    }

    public static HistoryEntry[] Filter(IEnumerable<HistoryEntry> entries, HistoryRange range, DateTimeOffset now)
    {
        var cutoff = Cutoff(range, now);
        return entries.Where(e => e.Time >= cutoff && e.Time <= now)
            .OrderByDescending(e => e.Time).ToArray();
    }
}
