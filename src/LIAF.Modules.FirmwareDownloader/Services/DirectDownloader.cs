using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using LIAF.Modules.FirmwareDownloader.Models;

namespace LIAF.Modules.FirmwareDownloader.Services;

public sealed class DirectDownloader
{
    private const int BufferSize = 81920;
    private readonly HttpClient _httpClient;

    public DirectDownloader(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    }

    public async Task<string> DownloadAsync(
        string url,
        string destinationPath,
        bool resumeIfExists = true,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var existingBytes = 0L;
        if (resumeIfExists && File.Exists(destinationPath))
        {
            existingBytes = new FileInfo(destinationPath).Length;
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (existingBytes > 0)
        {
            request.Headers.Range = new RangeHeaderValue(existingBytes, null);
        }

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (existingBytes > 0 && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            progress?.Report(new DownloadProgress(existingBytes, existingBytes, 0));
            return destinationPath;
        }

        response.EnsureSuccessStatusCode();

        var isPartial = response.StatusCode == HttpStatusCode.PartialContent;
        var startOffset = isPartial ? existingBytes : 0L;
        var contentLength = response.Content.Headers.ContentLength;
        long? totalBytes = contentLength.HasValue ? startOffset + contentLength.Value : null;

        await using var sourceStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using var targetStream = new FileStream(
            destinationPath,
            isPartial ? FileMode.Append : FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            BufferSize,
            useAsync: true);

        var buffer = new byte[BufferSize];
        var received = startOffset;
        var sessionBytes = 0L;
        var sw = Stopwatch.StartNew();
        var lastReport = TimeSpan.Zero;

        while (true)
        {
            var read = await sourceStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            await targetStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            received += read;
            sessionBytes += read;

            if (sw.Elapsed - lastReport >= TimeSpan.FromMilliseconds(150))
            {
                var speed = sw.Elapsed.TotalSeconds > 0 ? sessionBytes / sw.Elapsed.TotalSeconds : 0;
                progress?.Report(new DownloadProgress(received, totalBytes, speed));
                lastReport = sw.Elapsed;
            }
        }

        var finalSpeed = sw.Elapsed.TotalSeconds > 0 ? sessionBytes / sw.Elapsed.TotalSeconds : 0;
        progress?.Report(new DownloadProgress(received, totalBytes ?? received, finalSpeed));
        return destinationPath;
    }

    public static async Task<bool> VerifyMd5Async(
        string filePath,
        string expectedMd5Hex,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(expectedMd5Hex))
        {
            return true;
        }

        await using var stream = File.OpenRead(filePath);
        var hash = await MD5.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        var actualHex = Convert.ToHexString(hash);
        return actualHex.Equals(expectedMd5Hex.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public static async Task<bool> VerifySha256Async(
        string filePath,
        string expectedSha256Hex,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(expectedSha256Hex))
        {
            return true;
        }

        await using var stream = File.OpenRead(filePath);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        var actualHex = Convert.ToHexString(hash);
        return actualHex.Equals(expectedSha256Hex.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
