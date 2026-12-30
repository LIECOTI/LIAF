using LIAF.Core.Models;

namespace LIAF.Modules.AdbFastboot;

public sealed record RemoteFileEntry(
    string Name,
    string FullPath,
    bool IsDirectory,
    string Permissions,
    string SizeText)
{
    public string IconGlyph => IsDirectory ? "\uE8B7" : "\uE8A5";
}

public sealed class FileManagerService(AdbService adb)
{
    public async Task<IReadOnlyList<RemoteFileEntry>> ListDirectoryAsync(
        string? serial,
        string path,
        CancellationToken ct = default)
    {
        var normalized = NormalizePath(path);
        var res = await adb.ShellAsync(serial, $"ls -la \"{normalized}\"", cancellationToken: ct)
            .ConfigureAwait(false);

        if (!res.IsSuccess)
        {
            return [];
        }

        return ParseLsLa(normalized, res.StandardOutput);
    }

    public static IReadOnlyList<RemoteFileEntry> ParseLsLa(string basePath, string output)
    {
        var entries = new List<RemoteFileEntry>();
        foreach (var raw in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.Length < 10 || line.StartsWith("total ", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Permissions link owner group size date time name...
            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 8)
            {
                continue;
            }

            var perms = parts[0];
            var isDir = perms.StartsWith('d');
            var size = isDir ? "<DIR>" : FormatBytes(parts[4]);
            var name = string.Join(' ', parts.Skip(7));
            if (name is "." or "..")
            {
                continue;
            }

            // Strip symlink target display if present
            var arrowIdx = name.IndexOf(" -> ", StringComparison.Ordinal);
            if (arrowIdx > 0)
            {
                name = name[..arrowIdx];
            }

            var full = basePath == "/" ? $"/{name}" : $"{basePath.TrimEnd('/')}/{name}";
            entries.Add(new RemoteFileEntry(name, full, isDir, perms, size));
        }

        return entries
            .OrderByDescending(e => e.IsDirectory)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public Task<ToolResult> PullAsync(
        string? serial,
        string remotePath,
        string localPath,
        Action<string>? onOutput = null,
        Action<string>? onError = null,
        CancellationToken ct = default) =>
        adb.RunAsync(serial, ["pull", remotePath, localPath], onOutput, onError, ct);

    public Task<ToolResult> PushAsync(
        string? serial,
        string localPath,
        string remoteDir,
        Action<string>? onOutput = null,
        Action<string>? onError = null,
        CancellationToken ct = default) =>
        adb.RunAsync(serial, ["push", localPath, remoteDir], onOutput, onError, ct);

    public Task<ToolResult> DeleteAsync(
        string? serial,
        string remotePath,
        bool isDirectory,
        CancellationToken ct = default) =>
        adb.ShellAsync(serial, isDirectory ? $"rm -rf \"{remotePath}\"" : $"rm -f \"{remotePath}\"", cancellationToken: ct);

    public static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "/sdcard";
        }
        var p = path.Replace('\\', '/').Trim();
        return p.StartsWith('/') ? p : "/" + p;
    }

    private static string FormatBytes(string raw)
    {
        if (!long.TryParse(raw, out var bytes))
        {
            return raw;
        }

        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double val = bytes;
        var u = 0;
        while (val >= 1024 && u < units.Length - 1)
        {
            val /= 1024;
            u++;
        }
        return u == 0 ? $"{bytes} B" : $"{val:F1} {units[u]}";
    }
}
