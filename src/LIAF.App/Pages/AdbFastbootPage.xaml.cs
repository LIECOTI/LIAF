using System.Text;
using LIAF.Modules.AdbFastboot;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class AdbFastbootPage : Page
{
    private readonly AdbService _adb = new();
    private readonly FastbootService _fastboot = new();
    private readonly StringBuilder _log = new();

    public AdbFastbootPage()
    {
        InitializeComponent();
    }

    private void AppendLog(string line)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {line}");
            LogOutput.Text = _log.ToString();
            LogScrollViewer.ChangeView(null, LogScrollViewer.ScrollableHeight, null);
        });
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        _log.Clear();
        LogOutput.Text = "Лог очищен.";
    }

    private async void AdbReboot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag })
        {
            return;
        }

        var target = tag switch
        {
            "recovery" => AdbRebootTarget.Recovery,
            "bootloader" => AdbRebootTarget.Bootloader,
            "fastboot" => AdbRebootTarget.Fastboot,
            "sideload" => AdbRebootTarget.Sideload,
            "edl" => AdbRebootTarget.Edl,
            _ => AdbRebootTarget.System
        };

        AppendLog($"> adb reboot {tag}");
        var result = await _adb.RebootAsync(null, target, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void InstallApk_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".apk");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        AppendLog($"> adb install -r {path}");
        var result = await _adb.InstallApkAsync(null, path, allowDowngrade: false, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void SideloadZip_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".zip");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        AppendLog($"> adb sideload {path}");
        var result = await _adb.SideloadAsync(null, path, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void FastbootReboot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag })
        {
            return;
        }

        var target = tag switch
        {
            "bootloader" => FastbootRebootTarget.Bootloader,
            "fastbootd" => FastbootRebootTarget.Fastbootd,
            "recovery" => FastbootRebootTarget.Recovery,
            _ => FastbootRebootTarget.System
        };

        AppendLog($"> fastboot reboot {tag}");
        var result = await _fastboot.RebootAsync(null, target, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void FastbootGetVarAll_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> fastboot getvar all");
        var result = await _fastboot.GetVarAllAsync(null, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void RunCommand_Click(object sender, RoutedEventArgs e)
    {
        var raw = CommandInput.Text.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var args = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var isFastboot = ToolSelector.SelectedIndex == 1;

        AppendLog($"> {(isFastboot ? "fastboot" : "adb")} {raw}");
        var result = isFastboot
            ? await _fastboot.RunAsync(null, args, AppendLog, AppendLog)
            : await _adb.RunAsync(null, args, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode}, {result.Duration.TotalMilliseconds:F0} мс)");
    }
}
