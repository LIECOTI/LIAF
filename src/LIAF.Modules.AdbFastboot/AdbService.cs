using LIAF.Core.Abstractions;
using LIAF.Core.Models;
using LIAF.Core.Services;

namespace LIAF.Modules.AdbFastboot;

public enum AdbRebootTarget
{
    System,
    Recovery,
    Bootloader,
    Fastboot,
    Edl,
    Sideload
}

public sealed class AdbService
{
    private readonly ICommandRunner _runner;
    private readonly string _adbPath;

    public AdbService(ICommandRunner? runner = null, string? adbPath = null)
    {
        _runner = runner ?? new ProcessCommandRunner();
        _adbPath = string.IsNullOrWhiteSpace(adbPath) ? ToolLocator.GetAdbPath() : adbPath;
    }

    public string AdbPath => _adbPath;

    public Task<ToolResult> GetVersionAsync(CancellationToken cancellationToken = default) =>
        _runner.RunAsync(_adbPath, ["version"], cancellationToken: cancellationToken);

    public async Task<IReadOnlyList<DeviceInfo>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        var result = await _runner.RunAsync(_adbPath, ["devices", "-l"], cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            return [];
        }

        return ParseDevicesOutput(result.StandardOutput);
    }

    public static IReadOnlyList<DeviceInfo> ParseDevicesOutput(string output)
    {
        var devices = new List<DeviceInfo>();
        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) ||
                line.StartsWith("List of devices attached", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith('*'))
            {
                continue;
            }

            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            var serial = parts[0];
            var state = parts[1];
            string? model = null;
            string? product = null;
            string? device = null;
            string? transportId = null;

            for (var i = 2; i < parts.Length; i++)
            {
                var token = parts[i];
                var sep = token.IndexOf(':');
                if (sep <= 0)
                {
                    continue;
                }

                var key = token[..sep];
                var value = token[(sep + 1)..];
                switch (key)
                {
                    case "model": model = value; break;
                    case "product": product = value; break;
                    case "device": device = value; break;
                    case "transport_id": transportId = value; break;
                }
            }

            var mode = state.ToLowerInvariant() switch
            {
                "device" => DeviceMode.Adb,
                "recovery" => DeviceMode.Recovery,
                "sideload" => DeviceMode.Sideload,
                _ => DeviceMode.Unknown
            };

            devices.Add(new DeviceInfo(serial, mode, state, model, product, device, transportId));
        }

        return devices;
    }

    public Task<ToolResult> RunAsync(
        string? serial,
        IReadOnlyList<string> args,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default)
    {
        var fullArgs = BuildDeviceArgs(serial, args);
        return _runner.RunAsync(_adbPath, fullArgs, onOutputLine, onErrorLine, cancellationToken: cancellationToken);
    }

    public Task<ToolResult> ShellAsync(
        string? serial,
        string shellCommand,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(serial, ["shell", shellCommand], onOutputLine, onErrorLine, cancellationToken);

    public async Task<string?> GetPropertyAsync(
        string? serial,
        string propertyName,
        CancellationToken cancellationToken = default)
    {
        var result = await ShellAsync(serial, $"getprop {propertyName}", cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return result.IsSuccess ? result.StandardOutput.Trim() : null;
    }

    public Task<ToolResult> RebootAsync(
        string? serial,
        AdbRebootTarget target,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> args = target switch
        {
            AdbRebootTarget.System => ["reboot"],
            AdbRebootTarget.Recovery => ["reboot", "recovery"],
            AdbRebootTarget.Bootloader => ["reboot", "bootloader"],
            AdbRebootTarget.Fastboot => ["reboot", "fastboot"],
            AdbRebootTarget.Edl => ["reboot", "edl"],
            AdbRebootTarget.Sideload => ["reboot", "sideload"],
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, null)
        };

        return RunAsync(serial, args, onOutputLine, onErrorLine, cancellationToken);
    }

    public Task<ToolResult> InstallApkAsync(
        string? serial,
        string apkPath,
        bool allowDowngrade = false,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "install", "-r" };
        if (allowDowngrade)
        {
            args.Add("-d");
        }
        args.Add(apkPath);

        return RunAsync(serial, args, onOutputLine, onErrorLine, cancellationToken);
    }

    public Task<ToolResult> SideloadAsync(
        string? serial,
        string zipPath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(serial, ["sideload", zipPath], onOutputLine, onErrorLine, cancellationToken);

    private static List<string> BuildDeviceArgs(string? serial, IReadOnlyList<string> args)
    {
        var list = new List<string>(args.Count + 2);
        if (!string.IsNullOrWhiteSpace(serial))
        {
            list.Add("-s");
            list.Add(serial);
        }
        list.AddRange(args);
        return list;
    }
}
