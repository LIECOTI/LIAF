using LIAF.Core.Services;

namespace LIAF.Modules.ProtocolCli;

public static class PythonToolLocator
{
    public static string GetPythonLauncher()
    {
        if (OperatingSystem.IsWindows())
        {
            var py = ToolLocator.FindPlatformTool("py.exe");
            if (!string.IsNullOrWhiteSpace(py))
            {
                return py;
            }
            return "py";
        }

        return "python3";
    }

    public static string? FindScript(string folderName, string scriptFileName)
    {
        var baseDir = new DirectoryInfo(AppContext.BaseDirectory);

        for (var current = baseDir; current is not null; current = current.Parent)
        {
            var inTools = Path.Combine(current.FullName, "tools", folderName, scriptFileName);
            if (File.Exists(inTools))
            {
                return inTools;
            }

            var inSources = Path.Combine(current.FullName, "sources", folderName, scriptFileName);
            if (File.Exists(inSources))
            {
                return inSources;
            }
        }

        return null;
    }
}
