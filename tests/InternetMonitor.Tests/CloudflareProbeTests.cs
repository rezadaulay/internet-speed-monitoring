using System.Net;
using InternetMonitor.Core;

namespace InternetMonitor.Tests;

public class CloudflareProbeTests
{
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
