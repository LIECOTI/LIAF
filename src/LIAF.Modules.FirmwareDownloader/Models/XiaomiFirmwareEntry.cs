namespace LIAF.Modules.FirmwareDownloader.Models;

public sealed record XiaomiFirmwareEntry(
    string Name,
    string Codename,
    string Version,
    string Branch,
    string Method,
    string Android,
    string Date,
    string Size,
    string Md5,
    string Link)
{
    public static readonly IReadOnlyList<string> OfficialMirrors =
    [
        "cdnorg.d.miui.com",
        "bigota.d.miui.com",
        "hugeota.d.miui.com",
        "bn.d.miui.com"
    ];

    public string GetLinkWithMirror(string mirrorHost)
    {
        if (string.IsNullOrWhiteSpace(mirrorHost) || !Uri.TryCreate(Link, UriKind.Absolute, out var uri))
        {
            return Link;
        }

        if (!uri.Host.EndsWith(".d.miui.com", StringComparison.OrdinalIgnoreCase))
        {
            return Link;
        }

        var builder = new UriBuilder(uri) { Host = mirrorHost.Trim() };
        return builder.Uri.ToString();
    }
}
