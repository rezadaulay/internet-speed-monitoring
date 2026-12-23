using InternetMonitor.Core;

namespace InternetMonitor.Tests;

public class HistoryQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(HistoryRange.Hour1, 1)]
    [InlineData(HistoryRange.Hours6, 6)]
    [InlineData(HistoryRange.Hours12, 12)]
    [InlineData(HistoryRange.Day1, 24)]
    [InlineData(HistoryRange.Days2, 48)]
    [InlineData(HistoryRange.Week1, 168)]
    [InlineData(HistoryRange.Month1, 720)]
    public void FiltersAtInclusiveBoundaryAndSortsNewestFirst(HistoryRange range, int hours)
    {
        var cutoff = Now.AddHours(-hours);
        HistoryEntry[] entries =
        [
            new(cutoff.AddTicks(-1), MonitorState.Slow, 10),
            new(Now.AddMinutes(-1), MonitorState.Good, 40),
            new(cutoff, MonitorState.Offline, null),
            new(Now.AddTicks(1), MonitorState.Good, 50)
        ];
        var result = HistoryQuery.Filter(entries, range, Now);
        Assert.Equal(2, result.Length);
        Assert.Equal(entries[1], result[0]);
        Assert.Equal(entries[2], result[1]);
    }

    [Fact]
    public void MonthUsesCalendarMonthsAtMonthEndAndLeapYear()
    {
        var march31 = new DateTimeOffset(2024, 3, 31, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2024, 2, 29, 12, 0, 0, TimeSpan.Zero),
            HistoryQuery.Cutoff(HistoryRange.Month1, march31));
    }

    [Fact]
    public void OffsetsAreComparedAsInstants()
    {
        var entry = new HistoryEntry(Now.AddMinutes(-30).ToOffset(TimeSpan.FromHours(7)), MonitorState.Good, 50);
        Assert.Single(HistoryQuery.Filter([entry], HistoryRange.Hour1, Now));
    }

    [Fact]
    public void EmptyHistoryReturnsNoRecords()
    {
        Assert.Empty(HistoryQuery.Filter([], HistoryRange.Month1, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => HistoryQuery.Cutoff((HistoryRange)999, Now));
    }
}
