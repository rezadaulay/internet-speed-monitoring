using System.Net;
using InternetMonitor.Core;

namespace InternetMonitor.Tests;

public class CloudflareProbeTests
{
    [Fact]
    public async Task CancelDuringUploadReleasesTheSpeedTestLock()
    {
        var uploadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new StubHandler(async (request, token) =>
        {
            if (request.Method == HttpMethod.Post)
            {
                uploadStarted.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            }
            int size = request.RequestUri!.Query.Contains("1000000&") ? 1_000_000 : CloudflareProbe.SampleBytes;
            return Response(new byte[size]);
        });
        using var client = new HttpClient(handler);
        using var cancellation = new CancellationTokenSource();
        var probe = new CloudflareProbe(client);
        var manual = probe.MeasureFullAsync(cancellation.Token);
        await uploadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var automatic = probe.MeasureDownloadAsync(CancellationToken.None);
        Assert.False(automatic.IsCompleted);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manual);
        Assert.True(await automatic.WaitAsync(TimeSpan.FromSeconds(5)) > 0);
    }

    [Fact]
    public async Task ManualDownloadFailureDoesNotStartUpload()
    {
        var methods = new List<HttpMethod>();
        using var handler = new StubHandler((request, _) =>
        {
            methods.Add(request.Method);
            return Task.FromResult(Response([1]));
        });
        using var client = new HttpClient(handler);
        var probe = new CloudflareProbe(client);
        await Assert.ThrowsAsync<HttpRequestException>(() => probe.MeasureFullAsync(CancellationToken.None));
        Assert.Equal(new[] { HttpMethod.Get }, methods);
    }

    [Fact]
    public async Task AutomaticTestWaitsForManualTestToFinish()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        using var handler = new StubHandler(async (request, token) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                started.SetResult();
                await resume.Task.WaitAsync(token);
            }
            if (request.Method == HttpMethod.Post)
            {
                await request.Content!.CopyToAsync(Stream.Null, token);
                return Response([]);
            }
            int size = request.RequestUri!.Query.Contains("1000000&") ? 1_000_000 : CloudflareProbe.SampleBytes;
            return Response(new byte[size]);
        });
        using var client = new HttpClient(handler);
        var probe = new CloudflareProbe(client);
        var manual = probe.MeasureFullAsync(CancellationToken.None);
        await started.Task;
        var automatic = probe.MeasureDownloadAsync(CancellationToken.None);
        Assert.Equal(1, Volatile.Read(ref calls));
        resume.SetResult();
        await manual.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(await automatic.WaitAsync(TimeSpan.FromSeconds(5)) > 0);
        Assert.Equal(5, calls);
    }

    [Fact]
    public async Task PreCanceledManualTestSendsNoRequests()
    {
        int calls = 0;
        using var handler = new StubHandler((_, _) =>
        {
            calls++;
            return Task.FromResult(Response([]));
        });
        using var client = new HttpClient(handler);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new CloudflareProbe(client).MeasureFullAsync(cancellation.Token));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task ManualTestMeasuresBothDirectionsWithTwoSampleSizes()
    {
        var requests = new List<(HttpMethod Method, string Path, int Bytes)>();
        using var handler = new StubHandler(async (request, token) =>
        {
            var uri = request.RequestUri!;
            Assert.Equal("speed.cloudflare.com", uri.Host);
            if (request.Method == HttpMethod.Get)
            {
                int size = int.Parse(uri.Query.Split('&')[0][7..]);
                requests.Add((request.Method, uri.AbsolutePath, size));
                return Response(new byte[size]);
            }
            byte[] body = await request.Content!.ReadAsByteArrayAsync(token);
            requests.Add((request.Method, uri.AbsolutePath, body.Length));
            Assert.Equal("application/octet-stream", request.Content.Headers.ContentType!.MediaType);
            return Response([]);
        });
        using var client = new HttpClient(handler);
        var result = await new CloudflareProbe(client).MeasureFullAsync(CancellationToken.None);
        Assert.True(result.DownloadMbps > 0);
        Assert.True(result.UploadMbps > 0);
        Assert.Equal(new[]
        {
            (HttpMethod.Get, "/__down", 1_000_000), (HttpMethod.Get, "/__down", 4_000_000),
            (HttpMethod.Post, "/__up", 1_000_000), (HttpMethod.Post, "/__up", 4_000_000)
        }, requests);
    }

    [Fact]
    public async Task ManualUploadFailureDoesNotReturnPartialResult()
    {
        using var handler = new StubHandler((request, _) => Task.FromResult(
            request.Method == HttpMethod.Get
                ? Response(new byte[request.RequestUri!.Query.Contains("1000000&") ? 1_000_000 : CloudflareProbe.SampleBytes])
                : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var client = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new CloudflareProbe(client).MeasureFullAsync(CancellationToken.None));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
    }

    [Fact]
    public async Task ManualTestCanBeCancelledWhileWaitingForAutomaticTest()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        using var handler = new StubHandler(async (_, token) =>
        {
            Interlocked.Increment(ref calls);
            started.SetResult();
            await finish.Task.WaitAsync(token);
            return Response(new byte[CloudflareProbe.SampleBytes]);
        });
        using var client = new HttpClient(handler);
        var probe = new CloudflareProbe(client);
        var automatic = probe.MeasureDownloadAsync(CancellationToken.None);
        await started.Task;
        using var cancel = new CancellationTokenSource();
        var manual = probe.MeasureFullAsync(cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manual);
        finish.SetResult();
        Assert.True(await automatic > 0);
        Assert.Equal(1, calls);
    }

    [Theory]
    [InlineData(4_000_000, 1, 32)]
    [InlineData(1_000_000, 2, 4)]
    [InlineData(125_000, 1, 1)]
    public void ConvertsBytesAndSecondsToMegabits(long bytes, int seconds, double expected) =>
        Assert.Equal(expected, CloudflareProbe.CalculateMbps(bytes, TimeSpan.FromSeconds(seconds)), 6);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public void RejectsInvalidMeasurement(long bytes, int seconds) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CloudflareProbe.CalculateMbps(bytes, TimeSpan.FromSeconds(seconds)));

    [Fact]
    public async Task ReachabilityUsesOneByteAndDisablesCaching()
    {
        using var handler = new StubHandler((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("speed.cloudflare.com", request.RequestUri!.Host);
            Assert.Contains("bytes=1&", request.RequestUri.Query);
            Assert.True(request.Headers.CacheControl!.NoCache);
            Assert.True(request.Headers.CacheControl.NoStore);
            return Task.FromResult(Response(new byte[1]));
        });
        using var client = new HttpClient(handler);
        var probe = new CloudflareProbe(client);
        Assert.True(await probe.CheckReachabilityAsync(CancellationToken.None) >= 0);
    }

    [Fact]
    public async Task DownloadConsumesCompleteSample()
    {
        using var handler = new StubHandler((request, _) =>
        {
            Assert.Contains("bytes=4000000&", request.RequestUri!.Query);
            return Task.FromResult(Response(new byte[CloudflareProbe.SampleBytes]));
        });
        using var client = new HttpClient(handler);
        Assert.True(await new CloudflareProbe(client).MeasureDownloadAsync(CancellationToken.None) > 0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3_999_999)]
    public async Task TruncatedDownloadFails(int bytes)
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(Response(new byte[bytes])));
        using var client = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new CloudflareProbe(client).MeasureDownloadAsync(CancellationToken.None));
        Assert.Contains("incomplete", error.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.Found)]
    public async Task HttpFailureDoesNotBecomeASpeedResult(HttpStatusCode status)
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(status)));
        using var client = new HttpClient(handler);
        var error = await Assert.ThrowsAsync<HttpRequestException>(() =>
            new CloudflareProbe(client).CheckReachabilityAsync(CancellationToken.None));
        Assert.Equal(status, error.StatusCode);
    }

    [Fact]
    public async Task NetworkFailurePropagatesToCaller()
    {
        using var handler = new StubHandler((_, _) => throw new HttpRequestException("Network unavailable"));
        using var client = new HttpClient(handler);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            new CloudflareProbe(client).MeasureDownloadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task CallerCancellationStopsRequest()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        using var handler = new StubHandler((_, token) => Task.FromCanceled<HttpResponseMessage>(token));
        using var client = new HttpClient(handler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new CloudflareProbe(client).MeasureDownloadAsync(cancellation.Token));
    }

    [Fact]
    public async Task CancellationDuringBodyReadStopsMeasurement()
    {
        using var cancellation = new CancellationTokenSource();
        using var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new CancelOnReadStream(cancellation))
        }));
        using var client = new HttpClient(handler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new CloudflareProbe(client).MeasureDownloadAsync(cancellation.Token));
    }

    [Fact]
    public async Task DownloadHandlesManySmallReads()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new ChunkedStream(CloudflareProbe.SampleBytes, 4093))
        }));
        using var client = new HttpClient(handler);
        Assert.True(await new CloudflareProbe(client).MeasureDownloadAsync(CancellationToken.None) > 0);
    }

    [Fact]
    public async Task EmptyConnectionResponseIsNotReachable()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(Response([])));
        using var client = new HttpClient(handler);
        await Assert.ThrowsAsync<HttpRequestException>(() =>
            new CloudflareProbe(client).CheckReachabilityAsync(CancellationToken.None));
    }

    [Fact]
    public async Task EachRequestUsesANewCacheBuster()
    {
        var urls = new List<string>();
        using var handler = new StubHandler((request, _) =>
        {
            urls.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(Response([1]));
        });
        using var client = new HttpClient(handler);
        var probe = new CloudflareProbe(client);
        await probe.CheckReachabilityAsync(CancellationToken.None);
        await probe.CheckReachabilityAsync(CancellationToken.None);
        Assert.NotEqual(urls[0], urls[1]);
    }

    [Fact]
    public async Task InterruptedBodyDoesNotReturnPartialSpeed()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new InterruptedStream())
        }));
        using var client = new HttpClient(handler);
        await Assert.ThrowsAsync<IOException>(() =>
            new CloudflareProbe(client).MeasureDownloadAsync(CancellationToken.None));
    }

    private sealed class ChunkedStream(int length, int chunkSize) : MemoryStream(new byte[length])
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, chunkSize)], cancellationToken);
    }

    private sealed class InterruptedStream : MemoryStream
    {
        private bool read;
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (read) throw new IOException("Connection dropped during download");
            read = true;
            buffer.Span[0] = 1;
            return ValueTask.FromResult(1);
        }
    }

    private static HttpResponseMessage Response(byte[] data) =>
        new(HttpStatusCode.OK) { Content = new ByteArrayContent(data) };

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }

    private sealed class CancelOnReadStream(CancellationTokenSource cancellation) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellation.Cancel();
            return ValueTask.FromCanceled<int>(cancellationToken);
        }
    }
}
