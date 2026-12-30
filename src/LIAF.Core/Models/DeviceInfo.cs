namespace LIAF.Core.Models;

public enum DeviceMode
{
    Unknown,
    Adb,
    Recovery,
    Sideload,
    Fastboot,
    Fastbootd,
    SamsungDownload,
    QualcommEdl,
    MediaTekBrom,
    MediaTekPreloader
}

public sealed record DeviceInfo(
    string Serial,
    DeviceMode Mode,
    string State,
    string? Model = null,
    string? Product = null,
    string? Device = null,
    string? TransportId = null);
