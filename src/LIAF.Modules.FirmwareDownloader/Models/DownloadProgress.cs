namespace LIAF.Modules.FirmwareDownloader.Models;

public sealed record DownloadProgress(
    long BytesReceived,
    long? TotalBytes,
    double BytesPerSecond)
{
    public double? Percentage =>
        TotalBytes is > 0 ? Math.Clamp((double)BytesReceived / TotalBytes.Value * 100.0, 0.0, 100.0) : null;
}
