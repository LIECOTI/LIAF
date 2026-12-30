using LIAF.Core.Models;

namespace LIAF.Modules.AdbFastboot;

public sealed record InstalledAppInfo(string PackageName, bool IsSystem);

public sealed class AppManagerService(AdbService adb)
{
    public async Task<IReadOnlyList<InstalledAppInfo>> ListPackagesAsync(
        string? serial,
        bool includeSystem = false,
        CancellationToken cancellationToken = default)
    {
        var userTask = adb.ShellAsync(serial, "pm list packages -3", cancellationToken: cancellationToken);
        var allTask = includeSystem
            ? adb.ShellAsync(serial, "pm list packages -s", cancellationToken: cancellationToken)
            : Task.FromResult(new ToolResult(0, string.Empty, string.Empty, TimeSpan.Zero));

        await Task.WhenAll(userTask, allTask).ConfigureAwait(false);

        var apps = new List<InstalledAppInfo>();
        foreach (var pkg in ParsePackageList(userTask.Result.StandardOutput))
        {
            apps.Add(new InstalledAppInfo(pkg, IsSystem: false));
        }

        if (includeSystem)
        {
            foreach (var pkg in ParsePackageList(allTask.Result.StandardOutput))
            {
                apps.Add(new InstalledAppInfo(pkg, IsSystem: true));
            }
        }

        return apps.OrderBy(a => a.PackageName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static IReadOnlyList<string> ParsePackageList(string output)
    {
        var list = new List<string>();
        foreach (var raw in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line.StartsWith("package:", StringComparison.OrdinalIgnoreCase))
            {
                var pkg = line[8..].Trim();
                if (!string.IsNullOrEmpty(pkg))
                {
                    list.Add(pkg);
                }
            }
        }
        return list;
    }

    public Task<ToolResult> LaunchAsync(string? serial, string packageName, CancellationToken ct = default) =>
        adb.ShellAsync(serial, $"monkey -p {packageName} -c android.intent.category.LAUNCHER 1", cancellationToken: ct);

    public Task<ToolResult> ForceStopAsync(string? serial, string packageName, CancellationToken ct = default) =>
        adb.ShellAsync(serial, $"am force-stop {packageName}", cancellationToken: ct);

    public Task<ToolResult> ClearDataAsync(string? serial, string packageName, CancellationToken ct = default) =>
        adb.ShellAsync(serial, $"pm clear {packageName}", cancellationToken: ct);

    public Task<ToolResult> DisableAsync(string? serial, string packageName, CancellationToken ct = default) =>
        adb.ShellAsync(serial, $"pm disable-user --user 0 {packageName}", cancellationToken: ct);

    public Task<ToolResult> EnableAsync(string? serial, string packageName, CancellationToken ct = default) =>
        adb.ShellAsync(serial, $"pm enable {packageName}", cancellationToken: ct);

    public Task<ToolResult> UninstallAsync(string? serial, string packageName, bool keepData = false, CancellationToken ct = default) =>
        adb.ShellAsync(serial, keepData ? $"pm uninstall -k --user 0 {packageName}" : $"pm uninstall --user 0 {packageName}", cancellationToken: ct);
}
