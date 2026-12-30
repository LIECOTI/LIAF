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
    public const string RecommendedMirror = "bkt-sgp-miui-ota-update-alisgp.oss-ap-southeast-1.aliyuncs.com";

    public static readonly IReadOnlyList<string> OfficialMirrors =
    [
        RecommendedMirror,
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

        // Strip UI labels like " (Recommended)" if passed through.
        var cleanHost = mirrorHost.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0].Trim();
        if (string.IsNullOrEmpty(cleanHost))
        {
            return Link;
        }

        var isMiuiHost = uri.Host.EndsWith(".d.miui.com", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".aliyuncs.com", StringComparison.OrdinalIgnoreCase);

        if (!isMiuiHost)
        {
            return Link;
        }

        var builder = new UriBuilder(uri) { Host = cleanHost };
        return builder.Uri.ToString();
    }
}
