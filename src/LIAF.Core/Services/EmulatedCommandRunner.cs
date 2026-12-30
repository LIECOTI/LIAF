using System.Diagnostics;
using System.Text;
using LIAF.Core.Abstractions;
using LIAF.Core.Models;

namespace LIAF.Core.Services;

public sealed class EmulatedCommandRunner : ICommandRunner
{
    private readonly ProcessCommandRunner _real = new();

    public static bool IsEnabled { get; set; }
    public static string SimulatedMode { get; set; } = "adb"; // adb | fastboot | recovery | sideload
    public static event Action<string>? CommandLogged;

    public async Task<ToolResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        string? workingDirectory = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return await _real.RunAsync(fileName, arguments, onOutputLine, onErrorLine, workingDirectory, cancellationToken)
                .ConfigureAwait(false);
        }

        var sw = Stopwatch.StartNew();
        var exeName = Path.GetFileName(fileName);
        var cmdLine = $"[EMU] > {exeName} {string.Join(' ', arguments.Select(QuoteIfNeeded))}";
        CommandLogged?.Invoke(cmdLine);

        var joined = string.Join(' ', arguments);
        var isAdb = exeName.Contains("adb", StringComparison.OrdinalIgnoreCase);
        var isFastboot = exeName.Contains("fastboot", StringComparison.OrdinalIgnoreCase);

        var lines = new List<string>();
        var errLines = new List<string>();

        if (isAdb)
        {
            if (joined.StartsWith("devices", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add("List of devices attached");
                var state = SimulatedMode.ToLowerInvariant() switch
                {
                    "recovery" => "recovery",
                    "sideload" => "sideload",
                    "adb" => "device",
                    _ => null
                };
                if (state is not null)
                {
                    lines.Add($"EMU-DAVINCI-01\t{state} product:davinci model:Mi_9T device:davinci transport_id:1");
                }
            }
            else if (joined.Contains("echo BRAND=", StringComparison.Ordinal))
            {
                lines.AddRange([
                    "BRAND=Xiaomi",
                    "MODEL=Mi 9T (Simulated)",
                    "CODE=davinci",
                    "AND=16",
                    "SLOT=",
                    "BL=0",
                    "PLAT=sm6150",
                    "BUILD=LIAF.EMU.20261230",
                    "ARCH=arm64-v8a",
                    "KERN=4.14.357-emu",
                    "WMSIZE=Physical size: 1080x2340",
                    "WMDENS=Physical density: 440",
                    "---BAT---",
                    "  level: 78",
                    "  voltage: 4085",
                    "  temperature: 295",
                    "---MEM---",
                    "MemTotal:        5900000 kB",
                    "MemFree:          800000 kB",
                    "MemAvailable:    2400000 kB",
                    "---DF---",
                    "/dev/block/dm-0 116538240 62140200 54398040 53% /data"
                ]);
            }
            else if (joined.Contains("pm list packages -3", StringComparison.Ordinal))
            {
                lines.AddRange([
                    "package:com.telegram.messenger",
                    "package:com.github.android",
                    "package:org.mozilla.firefox",
                    "package:com.topjohnwu.magisk"
                ]);
            }
            else if (joined.Contains("pm list packages -s", StringComparison.Ordinal))
            {
                lines.AddRange([
                    "package:com.android.settings",
                    "package:com.android.systemui",
                    "package:com.android.vending"
                ]);
            }
            else if (joined.Contains("ls -la", StringComparison.Ordinal))
            {
                lines.AddRange([
                    "total 24",
                    "drwxrwx--- 4 root everybody 4096 2026-12-30 08:00 DCIM",
                    "drwxrwx--- 2 root everybody 4096 2026-12-30 08:15 Download",
                    "drwxrwx--- 2 root everybody 4096 2026-12-30 07:45 Documents",
                    "-rw-rw---- 1 root everybody 67108864 2026-12-30 08:20 boot.img",
                    "-rw-rw---- 1 root everybody 1548231200 2026-12-30 08:25 test_rom.zip"
                ]);
            }
            else if (joined.Contains("sideload", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add(cmdLine);
                lines.Add("serving: package.zip  (~47%)");
                lines.Add("serving: package.zip  (~100%)");
                lines.Add("Total xfer: 1.00x (EMU)");
            }
            else if (joined.Contains("install", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add(cmdLine);
                lines.Add("Performing Streamed Install");
                lines.Add("Success (EMU)");
            }
            else
            {
                lines.Add(cmdLine);
                lines.Add("[EMU] Simulated ADB command OK.");
            }
        }
        else if (isFastboot)
        {
            if (joined.StartsWith("devices", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(SimulatedMode, "fastboot", StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add("EMU-DAVINCI-01\tfastboot");
                }
            }
            else if (joined.Contains("flash", StringComparison.OrdinalIgnoreCase))
            {
                errLines.Add(cmdLine);
                errLines.Add("Sending partition image (65536 KB)... OKAY [  1.420s]");
                errLines.Add("Writing partition... OKAY [  0.810s]");
                errLines.Add("Finished. Total time: 2.230s (EMU)");
            }
            else if (joined.Contains("getvar all", StringComparison.OrdinalIgnoreCase))
            {
                errLines.Add(cmdLine);
                errLines.Add("(bootloader) product:davinci");
                errLines.Add("(bootloader) unlocked:yes");
                errLines.Add("(bootloader) variant:SM6150");
                errLines.Add("all: Done! (EMU)");
            }
            else
            {
                errLines.Add(cmdLine);
                errLines.Add("OKAY [  0.050s]");
                errLines.Add("Finished. Total time: 0.050s (EMU)");
            }
        }
        else
        {
            lines.Add(cmdLine);
            lines.Add("[EMU] Simulated protocol command OK.");
        }

        await Task.Delay(80, cancellationToken).ConfigureAwait(false);

        var stdout = new StringBuilder();
        foreach (var line in lines)
        {
            stdout.AppendLine(line);
            onOutputLine?.Invoke(line);
        }

        var stderr = new StringBuilder();
        foreach (var line in errLines)
        {
            stderr.AppendLine(line);
            onErrorLine?.Invoke(line);
        }

        sw.Stop();
        return new ToolResult(0, stdout.ToString(), stderr.ToString(), sw.Elapsed);
    }

    private static string QuoteIfNeeded(string arg) =>
        arg.Contains(' ') ? $"\"{arg}\"" : arg;
}
