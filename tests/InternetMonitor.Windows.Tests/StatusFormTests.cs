using System.Diagnostics;
using System.Windows.Forms;
using System.Windows.Forms.Automation;
using InternetMonitor.Core;
using InternetMonitor.Windows;

namespace InternetMonitor.Windows.Tests;

public class StatusFormTests
{
    [Fact]
    public Task SuccessfulTestShowsResultsAndAnnouncesCompletion() => RunOnStaAsync(async () =>
    {
        var pending = new TaskCompletionSource<SpeedTestResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        using var form = new StatusForm(_ => { calls++; return pending.Task; });
        form.Show();
        var button = Find<Button>(form, "TestNow");
        var feedback = Find<Label>(form, "TestFeedback");
        var download = Find<Label>(form, "DownloadResult");
        var upload = Find<Label>(form, "UploadResult");

        Assert.Equal(AutomationLiveSetting.Polite, feedback.LiveSetting);
        Assert.Equal("Download: no result", download.AccessibleName);
        form.StartTest();
        form.StartTest();
        Assert.Equal(1, calls);
        Assert.Equal("Cancel Test", button.Text);
        Assert.Contains("Testing", feedback.Text);

        pending.SetResult(new SpeedTestResult(42.5, 18.5));
        await WaitUntilAsync(() => button.Text == "Test Now");
        Assert.Contains("Mbps", download.Text);
        Assert.Contains(download.Text, download.AccessibleName);
        Assert.Contains(upload.Text, upload.AccessibleName);
        Assert.Contains("Test complete", feedback.Text);
        Assert.Contains(download.Text, feedback.AccessibleName);
        Assert.Contains(upload.Text, feedback.AccessibleName);
    });

    [Fact]
    public Task CancelButtonStopsTestAndAllowsRetry() => RunOnStaAsync(async () =>
    {
        CancellationToken captured = default;
        using var form = new StatusForm(async token =>
        {
            captured = token;
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new SpeedTestResult(1, 1);
        });
        form.Show();
        var button = Find<Button>(form, "TestNow");
        form.StartTest();
        button.PerformClick();
        await WaitUntilAsync(() => button.Text == "Test Now");
        Assert.True(captured.IsCancellationRequested);
        Assert.Equal("Test canceled.", Find<Label>(form, "TestFeedback").Text);
        Assert.Equal("—", Find<Label>(form, "DownloadResult").Text);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FailedTestClearsPreviousResultsAndOffersRetry(bool timeout) => RunOnStaAsync(async () =>
    {
        int calls = 0;
        using var form = new StatusForm(_ => ++calls == 1
            ? Task.FromResult(new SpeedTestResult(30, 15))
            : Task.FromException<SpeedTestResult>(timeout
                ? new OperationCanceledException("Timed out")
                : new HttpRequestException("Unavailable")));
        form.Show();
        form.StartTest();
        var button = Find<Button>(form, "TestNow");
        await WaitUntilAsync(() => button.Text == "Test Now");
        Assert.NotEqual("—", Find<Label>(form, "DownloadResult").Text);
        form.StartTest();
        await WaitUntilAsync(() => button.Text == "Test Now");
        Assert.Equal("—", Find<Label>(form, "DownloadResult").Text);
        Assert.Equal("—", Find<Label>(form, "UploadResult").Text);
        Assert.Contains("try again", Find<Label>(form, "TestFeedback").Text);
    });

    [Fact]
    public Task ClosingStatusCancelsInFlightTest() => RunOnStaAsync(async () =>
    {
        CancellationToken captured = default;
        using var form = new StatusForm(async token =>
        {
            captured = token;
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new SpeedTestResult(1, 1);
        });
        form.Show();
        form.StartTest();
        form.Close();
        Assert.True(captured.IsCancellationRequested);
        await Task.Delay(50);
    });

    [Theory]
    [InlineData(360, 240)]
    [InlineData(460, 330)]
    [InlineData(700, 500)]
    public Task ActionsStayVisibleWhenResized(int width, int height) => RunOnStaAsync(() =>
    {
        using var form = new StatusForm(_ => Task.FromResult(new SpeedTestResult(1, 1)));
        form.Show();
        form.ClientSize = new Size(width, height);
        form.PerformLayout();
        Application.DoEvents();
        var content = Find<Panel>(form, "StatusContent");
        var test = Find<Button>(form, "TestNow");
        var close = Find<Button>(form, "CloseStatus");
        Assert.True(content.AutoScroll);
        foreach (var control in new Control[] { test, close })
        {
            var bounds = form.RectangleToClient(control.RectangleToScreen(control.ClientRectangle));
            Assert.True(form.ClientRectangle.Contains(bounds), $"Button outside window: {bounds}");
            Assert.True(bounds.Top >= content.Bottom + form.Padding.Top);
        }
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(MonitorState.Checking)]
    [InlineData(MonitorState.Good)]
    [InlineData(MonitorState.Slow)]
    [InlineData(MonitorState.Offline)]
    [InlineData(MonitorState.TestUnavailable)]
    public void HighContrastUsesSystemTextColor(MonitorState state)
    {
        Assert.Equal(SystemColors.ControlText.ToArgb(), Ui.StateColor(state, true).ToArgb());
        Assert.Equal(Ui.StateColor(state, false).ToArgb(), state switch
        {
            MonitorState.Good => Color.SeaGreen.ToArgb(),
            MonitorState.Slow => Color.DarkGoldenrod.ToArgb(),
            MonitorState.Offline => Color.Firebrick.ToArgb(),
            _ => Color.DimGray.ToArgb()
        });
    }

    private static T Find<T>(Form form, string name) where T : Control =>
        Assert.IsType<T>(Assert.Single(form.Controls.Find(name, true)));

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed > TimeSpan.FromSeconds(5)) throw new TimeoutException("UI did not update.");
            await Task.Delay(20);
        }
    }

    // WinForms controls and their continuations must run on an STA with a message pump.
    private static Task RunOnStaAsync(Func<Task> action)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                using var dispatcher = new Control();
                _ = dispatcher.Handle;
                dispatcher.BeginInvoke(new Action(async () =>
                {
                    try { await action(); done.TrySetResult(); }
                    catch (Exception ex) { done.TrySetException(ex); }
                    finally { Application.ExitThread(); }
                }));
                Application.Run();
            }
            catch (Exception ex) { done.TrySetException(ex); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task.WaitAsync(TimeSpan.FromSeconds(20));
    }
}
