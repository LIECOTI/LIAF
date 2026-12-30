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
    string BuildVersion);

public static class AppState
{
    public static AdbService Adb { get; } = new();
    public static FastbootService Fastboot { get; } = new();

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
        BuildVersion: "—");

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
            var brand = Adb.GetPropertyAsync(active.Serial, "ro.product.brand");
            var model = Adb.GetPropertyAsync(active.Serial, "ro.product.model");
            var code = Adb.GetPropertyAsync(active.Serial, "ro.product.device");
            var android = Adb.GetPropertyAsync(active.Serial, "ro.build.version.release");
            var slot = Adb.GetPropertyAsync(active.Serial, "ro.boot.slot_suffix");
            var bl = Adb.GetPropertyAsync(active.Serial, "ro.boot.flash.locked");
            var platform = Adb.GetPropertyAsync(active.Serial, "ro.board.platform");
            var build = Adb.GetPropertyAsync(active.Serial, "ro.build.display.id");

            await Task.WhenAll(brand, model, code, android, slot, bl, platform, build).ConfigureAwait(false);

            var blText = bl.Result switch
            {
                "1" => "locked",
                "0" => "unlocked",
                _ => "—"
            };
            var slotText = string.IsNullOrWhiteSpace(slot.Result) ? "A Only" : slot.Result.TrimStart('_').ToUpperInvariant();

            CurrentSnapshot = new DeviceSnapshot(
                Serial: active.Serial,
                Status: "Android",
                Brand: Fallback(brand.Result),
                Model: Fallback(model.Result ?? active.Model),
                CodeName: Fallback(code.Result ?? active.Device),
                AndroidVersion: Fallback(android.Result),
                Slot: slotText,
                Bootloader: blText,
                Platform: Fallback(platform.Result),
                BuildVersion: Fallback(build.Result));
        }
        else
        {
            CurrentSnapshot = new DeviceSnapshot(
                Serial: active.Serial,
                Status: active.Mode.ToString(),
                Brand: "—",
                Model: Fallback(active.Model),
                CodeName: Fallback(active.Device),
                AndroidVersion: "—",
                Slot: "—",
                Bootloader: "—",
                Platform: "—",
                BuildVersion: "—");
        }

        StateChanged?.Invoke();
    }

    private static string Fallback(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value.Trim();
}
