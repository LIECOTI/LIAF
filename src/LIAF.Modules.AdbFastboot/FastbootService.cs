using LIAF.Core.Abstractions;
using LIAF.Core.Models;
using LIAF.Core.Services;

namespace LIAF.Modules.AdbFastboot;

public enum FastbootRebootTarget
{
    System,
    Bootloader,
    Fastbootd,
    Recovery
}

public sealed class FastbootService
{
    private readonly ICommandRunner _runner;
    private readonly string _fastbootPath;

    public FastbootService(ICommandRunner? runner = null, string? fastbootPath = null)
    {
        _runner = runner ?? new ProcessCommandRunner();
        _fastbootPath = string.IsNullOrWhiteSpace(fastbootPath) ? ToolLocator.GetFastbootPath() : fastbootPath;
    }

    public string FastbootPath => _fastbootPath;

    public Task<ToolResult> GetVersionAsync(CancellationToken cancellationToken = default) =>
        _runner.RunAsync(_fastbootPath, ["--version"], cancellationToken: cancellationToken);

    public async Task<IReadOnlyList<DeviceInfo>> GetDevicesAsync(CancellationToken cancellationToken = default)
    {
        var result = await _runner.RunAsync(_fastbootPath, ["devices"], cancellationToken: cancellationToken)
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
            if (string.IsNullOrEmpty(line))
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
            var mode = state.Equals("fastbootd", StringComparison.OrdinalIgnoreCase)
                ? DeviceMode.Fastbootd
                : DeviceMode.Fastboot;

            devices.Add(new DeviceInfo(serial, mode, state));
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
        return _runner.RunAsync(_fastbootPath, fullArgs, onOutputLine, onErrorLine, cancellationToken: cancellationToken);
    }

    public Task<ToolResult> GetVarAllAsync(
        string? serial,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(serial, ["getvar", "all"], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> FlashPartitionAsync(
        string? serial,
        string partition,
        string imagePath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(serial, ["flash", partition, imagePath], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> ErasePartitionAsync(
        string? serial,
        string partition,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(serial, ["erase", partition], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> BootImageAsync(
        string? serial,
        string imagePath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(serial, ["boot", imagePath], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> SetActiveSlotAsync(
        string? serial,
        string slot,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(serial, ["set_active", slot], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> RebootAsync(
        string? serial,
        FastbootRebootTarget target,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> args = target switch
        {
            FastbootRebootTarget.System => ["reboot"],
            FastbootRebootTarget.Bootloader => ["reboot", "bootloader"],
            FastbootRebootTarget.Fastbootd => ["reboot", "fastboot"],
            FastbootRebootTarget.Recovery => ["reboot", "recovery"],
            _ => throw new ArgumentOutOfRangeException(nameof(target), target, null)
        };

        return RunAsync(serial, args, onOutputLine, onErrorLine, cancellationToken);
    }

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
