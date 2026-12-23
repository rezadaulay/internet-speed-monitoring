using System.Diagnostics;
using System.Net.Http.Headers;

namespace InternetMonitor.Core;

public sealed class CloudflareProbe
{
    public const int SampleBytes = 4_000_000;
    private readonly HttpClient client;

    public CloudflareProbe(HttpClient client) => this.client = client;

    public async Task<double> CheckReachabilityAsync(CancellationToken cancellationToken)
    {
        var result = await DownloadAsync(1, TimeSpan.FromSeconds(10), cancellationToken);
        return result.Elapsed.TotalMilliseconds;
    }

    public async Task<double> MeasureDownloadAsync(CancellationToken cancellationToken)
    {
        var result = await DownloadAsync(SampleBytes, TimeSpan.FromSeconds(45), cancellationToken);
        return CalculateMbps(result.Bytes, result.Elapsed);
    }

    public static double CalculateMbps(long bytes, TimeSpan elapsed)
    {
        if (bytes <= 0 || elapsed <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(bytes));
        return bytes * 8.0 / elapsed.TotalSeconds / 1_000_000;
    }

    private async Task<(long Bytes, TimeSpan Elapsed)> DownloadAsync(
        int expectedBytes, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://speed.cloudflare.com/__down?bytes={expectedBytes}&_={Guid.NewGuid():N}");
        request.Headers.CacheControl = new CacheControlHeaderValue { NoCache = true, NoStore = true };
        var watch = Stopwatch.StartNew();
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
        byte[] buffer = new byte[64 * 1024];
        long bytes = 0;
        while (bytes < expectedBytes)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, expectedBytes - bytes)), deadline.Token);
            if (read == 0) break;
            bytes += read;
        }
        watch.Stop();
        if (bytes != expectedBytes)
            throw new HttpRequestException("The test response was incomplete.");
        return (bytes, watch.Elapsed);
    }
}
