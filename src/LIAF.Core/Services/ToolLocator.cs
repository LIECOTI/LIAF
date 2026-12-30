namespace LIAF.Core.Services;

public static class ToolLocator
{
    public static string? FindPlatformTool(string executableName)
    {
        var baseDir = new DirectoryInfo(AppContext.BaseDirectory);

        // Search alongside the executable and up parent folders (convenient during local dev).
        for (var current = baseDir; current is not null; current = current.Parent)
        {
            var candidate = Path.Combine(current.FullName, "tools", "platform-tools", executableName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            var direct = Path.Combine(current.FullName, "platform-tools", executableName);
            if (File.Exists(direct))
            {
                return direct;
            }
        }

        // Fall back to system PATH.
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathEnv))
        {
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = dir.Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(trimmed))
                {
                    continue;
                }

                var candidate = Path.Combine(trimmed, executableName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    public static string GetAdbPath() =>
        FindPlatformTool(OperatingSystem.IsWindows() ? "adb.exe" : "adb")
        ?? (OperatingSystem.IsWindows() ? "adb.exe" : "adb");

    public static string GetFastbootPath() =>
        FindPlatformTool(OperatingSystem.IsWindows() ? "fastboot.exe" : "fastboot")
        ?? (OperatingSystem.IsWindows() ? "fastboot.exe" : "fastboot");
}
