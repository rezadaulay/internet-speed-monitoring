using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace InternetMonitor.Core;

public sealed record SpeedTestResult(double DownloadMbps, double UploadMbps);

public sealed class CloudflareProbe
{
    public const int SampleBytes = 4_000_000;
    private readonly HttpClient client;
    private readonly SemaphoreSlim speedTests = new(1, 1);

    public CloudflareProbe(HttpClient client) => this.client = client;

    public async Task<double> CheckReachabilityAsync(CancellationToken cancellationToken)
    {
        var result = await DownloadAsync(1, TimeSpan.FromSeconds(10), cancellationToken);
        return result.Elapsed.TotalMilliseconds;
    }

    public async Task<double> MeasureDownloadAsync(CancellationToken cancellationToken)
    {
        await speedTests.WaitAsync(cancellationToken);
        try
        {
            var result = await DownloadAsync(SampleBytes, TimeSpan.FromSeconds(45), cancellationToken);
            return CalculateMbps(result.Bytes, result.Elapsed);
        }
        finally { speedTests.Release(); }
    }

    public async Task<SpeedTestResult> MeasureFullAsync(CancellationToken cancellationToken)
    {
        await speedTests.WaitAsync(cancellationToken);
        try
        {
            // Use two sample sizes in each direction. Automatic checks remain download-only.
            int[] sizes = [1_000_000, SampleBytes];
            long downloadBytes = 0, uploadBytes = 0;
            TimeSpan downloadTime = TimeSpan.Zero, uploadTime = TimeSpan.Zero;
            foreach (int size in sizes)
            {
                var sample = await DownloadAsync(size, TimeSpan.FromSeconds(45), cancellationToken);
                downloadBytes += sample.Bytes;
                downloadTime += sample.Elapsed;
            }
            byte[] payload = RandomNumberGenerator.GetBytes(SampleBytes);
            foreach (int size in sizes)
            {
                var sample = await UploadAsync(payload, size, cancellationToken);
                uploadBytes += sample.Bytes;
                uploadTime += sample.Elapsed;
            }
            return new SpeedTestResult(CalculateMbps(downloadBytes, downloadTime),
                CalculateMbps(uploadBytes, uploadTime));
        }
        finally { speedTests.Release(); }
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

    private async Task<(long Bytes, TimeSpan Elapsed)> UploadAsync(
        byte[] payload, int size, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(45));
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://speed.cloudflare.com/__up?_={Guid.NewGuid():N}");
        request.Content = new ByteArrayContent(payload, 0, size);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var watch = Stopwatch.StartNew();
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        watch.Stop();
        response.EnsureSuccessStatusCode();
        return (size, watch.Elapsed);
    }
}
