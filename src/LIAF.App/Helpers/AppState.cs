using System.Globalization;
using LIAF.Core.Models;
using LIAF.Modules.AdbFastboot;

namespace LIAF_App.Helpers;

public sealed record DeviceSnapshot(
    string? Serial,
    string Status,
    string Brand,
    string Model,
    string CodeName,
    string AndroidVersion,
    string Slot,
    string Bootloader,
    string Platform,
    string BuildVersion,
    string CpuArch,
    string Resolution,
    string Density,
    string Kernel,
    string BatteryText,
    double BatteryPercent,
    string BatteryDetail,
    string StorageText,
    double StoragePercent,
    string MemoryText,
    double MemoryPercent);

public static class AppState
{
    public static AdbService Adb { get; } = new();
    public static FastbootService Fastboot { get; } = new();
    public static AppManagerService Apps { get; } = new(Adb);
    public static FileManagerService Files { get; } = new(Adb);

    public static IReadOnlyList<DeviceInfo> Devices { get; private set; } = [];
    public static string? SelectedSerial { get; set; }
    public static DeviceSnapshot CurrentSnapshot { get; private set; } = EmptySnapshot();

    public static event Action? StateChanged;

    public static DeviceSnapshot EmptySnapshot() => new(
        Serial: null,
        Status: "—",
        Brand: "—",
        Model: "—",
        CodeName: "—",
        AndroidVersion: "—",
        Slot: "—",
        Bootloader: "—",
        Platform: "—",
        BuildVersion: "—",
        CpuArch: "—",
        Resolution: "—",
        Density: "—",
        Kernel: "—",
        BatteryText: "—",
        BatteryPercent: 0,
        BatteryDetail: "—",
        StorageText: "—",
        StoragePercent: 0,
        MemoryText: "—",
        MemoryPercent: 0);

    public static async Task RefreshAsync()
    {
        var adbTask = Adb.GetDevicesAsync();
        var fastbootTask = Fastboot.GetDevicesAsync();
        await Task.WhenAll(adbTask, fastbootTask).ConfigureAwait(false);

        var all = adbTask.Result.Concat(fastbootTask.Result).ToList();
        Devices = all;

        var active = !string.IsNullOrWhiteSpace(SelectedSerial)
            ? all.FirstOrDefault(d => d.Serial == SelectedSerial) ?? all.FirstOrDefault()
            : all.FirstOrDefault();

        if (active is null)
        {
            SelectedSerial = null;
            CurrentSnapshot = EmptySnapshot();
            StateChanged?.Invoke();
            return;
        }

        SelectedSerial = active.Serial;

        if (active.Mode == DeviceMode.Adb)
        {
            // Fetch all properties + battery/RAM/storage/kernel/display in one fast shell call.
            const string script =
                "echo BRAND=$(getprop ro.product.brand);" +
                "echo MODEL=$(getprop ro.product.model);" +
                "echo CODE=$(getprop ro.product.device);" +
                "echo AND=$(getprop ro.build.version.release);" +
                "echo SLOT=$(getprop ro.boot.slot_suffix);" +
                "echo BL=$(getprop ro.boot.flash.locked);" +
                "echo PLAT=$(getprop ro.board.platform);" +
                "echo BUILD=$(getprop ro.build.display.id);" +
                "echo ARCH=$(getprop ro.product.cpu.abi);" +
                "echo KERN=$(uname -r);" +
                "echo WMSIZE=$(wm size | tail -n 1);" +
                "echo WMDENS=$(wm density | tail -n 1);" +
                "echo ---BAT---; dumpsys battery | grep -E 'level:|voltage:|temperature:';" +
                "echo ---MEM---; head -n 3 /proc/meminfo;" +
                "echo ---DF---; df -k /data | tail -n 1";

            var res = await Adb.ShellAsync(active.Serial, script).ConfigureAwait(false);
            CurrentSnapshot = ParseAdbSnapshot(active, res.StandardOutput);
        }
        else
        {
            CurrentSnapshot = EmptySnapshot() with
            {
                Serial = active.Serial,
                Status = active.Mode.ToString(),
                Model = Fallback(active.Model),
                CodeName = Fallback(active.Device)
            };
        }

        StateChanged?.Invoke();
    }

    private static DeviceSnapshot ParseAdbSnapshot(DeviceInfo active, string output)
    {
        var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var section = "kv";
        var batLines = new List<string>();
        var memLines = new List<string>();
        var dfLines = new List<string>();

        foreach (var raw in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = raw.Trim();
            if (line == "---BAT---") { section = "bat"; continue; }
            if (line == "---MEM---") { section = "mem"; continue; }
            if (line == "---DF---") { section = "df"; continue; }

            switch (section)
            {
                case "bat": batLines.Add(line); break;
                case "mem": memLines.Add(line); break;
                case "df": dfLines.Add(line); break;
                default:
                    var eq = line.IndexOf('=');
                    if (eq > 0)
                    {
                        kv[line[..eq]] = line[(eq + 1)..].Trim();
                    }
                    break;
            }
        }

        string Get(string key, string? fallback = null) =>
            kv.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val) ? val : Fallback(fallback);

        var blText = Get("BL") switch
        {
            "1" => "locked",
            "0" => "unlocked",
            _ => "—"
        };
        var rawSlot = kv.TryGetValue("SLOT", out var sl) ? sl.TrimStart('_') : "";
        var slotText = string.IsNullOrWhiteSpace(rawSlot) ? "A Only" : rawSlot.ToUpperInvariant();

        // Display
        var wmSize = kv.TryGetValue("WMSIZE", out var sz) ? sz.Split(':').Last().Trim() : "—";
        var wmDens = kv.TryGetValue("WMDENS", out var dn) ? dn.Split(':').Last().Trim() : "—";

        // Battery
        double batPct = 0;
        var batText = "—";
        var volt = "";
        var temp = "";
        foreach (var line in batLines)
        {
            if (line.StartsWith("level:", StringComparison.OrdinalIgnoreCase) &&
                double.TryParse(line[6..].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var lvl))
            {
                batPct = lvl;
                batText = $"{lvl:0}%";
            }
            else if (line.StartsWith("voltage:", StringComparison.OrdinalIgnoreCase) &&
                     double.TryParse(line[8..].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var mv))
            {
                volt = $"{mv / 1000.0:0.00}V";
            }
            else if (line.StartsWith("temperature:", StringComparison.OrdinalIgnoreCase) &&
                     double.TryParse(line[12..].Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var t))
            {
                temp = $"{t / 10.0:0.0}°C";
            }
        }
        var batDetail = string.Join("  ", new[] { volt, temp }.Where(s => !string.IsNullOrEmpty(s)));
        if (string.IsNullOrEmpty(batDetail)) batDetail = "—";

        // RAM
        double memTotalKb = 0, memAvailKb = 0;
        foreach (var line in memLines)
        {
            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2 && double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var kb))
            {
                if (parts[0].StartsWith("MemTotal", StringComparison.OrdinalIgnoreCase)) memTotalKb = kb;
                else if (parts[0].StartsWith("MemAvailable", StringComparison.OrdinalIgnoreCase)) memAvailKb = kb;
            }
        }
        double memPct = memTotalKb > 0 ? Math.Clamp((memTotalKb - memAvailKb) / memTotalKb * 100.0, 0, 100) : 0;
        var memText = memTotalKb > 0
            ? $"{(memTotalKb - memAvailKb) / 1048576.0:0.1} / {memTotalKb / 1048576.0:0.1} GB"
            : "—";

        // Storage (/data)
        double stoPct = 0;
        var stoText = "—";
        if (dfLines.Count > 0)
        {
            var parts = dfLines[^1].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 4 &&
                double.TryParse(parts[1], NumberStyles.Any, CultureInfo.InvariantCulture, out var totalKb) &&
                double.TryParse(parts[2], NumberStyles.Any, CultureInfo.InvariantCulture, out var usedKb) &&
                totalKb > 0)
            {
                stoPct = Math.Clamp(usedKb / totalKb * 100.0, 0, 100);
                stoText = $"{usedKb / 1048576.0:0.1} / {totalKb / 1048576.0:0.1} GB";
            }
        }

        return new DeviceSnapshot(
            Serial: active.Serial,
            Status: "Android",
            Brand: Get("BRAND"),
            Model: Get("MODEL", active.Model),
            CodeName: Get("CODE", active.Device),
            AndroidVersion: Get("AND"),
            Slot: slotText,
            Bootloader: blText,
            Platform: Get("PLAT"),
            BuildVersion: Get("BUILD"),
            CpuArch: Get("ARCH"),
            Resolution: string.IsNullOrWhiteSpace(wmSize) ? "—" : wmSize,
            Density: string.IsNullOrWhiteSpace(wmDens) ? "—" : wmDens,
            Kernel: Get("KERN"),
            BatteryText: batText,
            BatteryPercent: batPct,
            BatteryDetail: batDetail,
            StorageText: stoText,
            StoragePercent: stoPct,
            MemoryText: memText,
            MemoryPercent: memPct);
    }

    private static string Fallback(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
}
