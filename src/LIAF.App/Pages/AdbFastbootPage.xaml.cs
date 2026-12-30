using System.Text;
using LIAF.Modules.AdbFastboot;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace LIAF_App.Pages;

public sealed partial class AdbFastbootPage : Page
{
    private const string AutoDeviceLabel = "Авто (единственное)";

    private readonly AdbService _adb = new();
    private readonly FastbootService _fastboot = new();
    private readonly StringBuilder _log = new();

    public AdbFastbootPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await RefreshDevicesAsync();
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

    private string? GetSelectedSerial()
    {
        if (DeviceSelector.SelectedItem is ComboBoxItem { Tag: string serial } &&
            !string.IsNullOrWhiteSpace(serial))
        {
            return serial;
        }

        return null;
    }

    private async Task RefreshDevicesAsync()
    {
        var previousSerial = GetSelectedSerial();
        DeviceSelector.Items.Clear();
        DeviceSelector.Items.Add(new ComboBoxItem { Content = AutoDeviceLabel, Tag = string.Empty });

        try
        {
            var adbTask = _adb.GetDevicesAsync();
            var fastbootTask = _fastboot.GetDevicesAsync();
            await Task.WhenAll(adbTask, fastbootTask);

            var selectedIndex = 0;
            foreach (var device in adbTask.Result.Concat(fastbootTask.Result))
            {
                var label = string.IsNullOrWhiteSpace(device.Model)
                    ? $"{device.Serial} ({device.Mode})"
                    : $"{device.Model} — {device.Serial} ({device.Mode})";

                DeviceSelector.Items.Add(new ComboBoxItem { Content = label, Tag = device.Serial });
                if (previousSerial is not null && device.Serial == previousSerial)
                {
                    selectedIndex = DeviceSelector.Items.Count - 1;
                }
            }

            DeviceSelector.SelectedIndex = selectedIndex;
        }
        catch (Exception ex)
        {
            DeviceSelector.SelectedIndex = 0;
            AppendLog($"Ошибка обновления списка устройств: {ex.Message}");
        }
    }

    private async void RefreshDevices_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync();
    }

    private string GetSelectedPartition()
    {
        if (!string.IsNullOrWhiteSpace(PartitionSelector.Text))
        {
            return PartitionSelector.Text.Trim();
        }

        return (PartitionSelector.SelectedItem as ComboBoxItem)?.Content?.ToString()?.Trim() ?? string.Empty;
    }

    private async Task<bool> ConfirmAsync(string title, string content, string primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "Отмена",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private void CopyLog_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(LogOutput.Text);
        Clipboard.SetContent(package);
        AppendLog("Лог скопирован в буфер обмена.");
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

        var serial = GetSelectedSerial();
        AppendLog($"> adb {(serial is null ? "" : $"-s {serial} ")}reboot {tag}");
        var result = await _adb.RebootAsync(serial, target, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void InstallApk_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".apk");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var serial = GetSelectedSerial();
        AppendLog($"> adb {(serial is null ? "" : $"-s {serial} ")}install -r {path}");
        var result = await _adb.InstallApkAsync(serial, path, allowDowngrade: false, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void SideloadZip_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".zip");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var serial = GetSelectedSerial();
        AppendLog($"> adb {(serial is null ? "" : $"-s {serial} ")}sideload {path}");
        var result = await _adb.SideloadAsync(serial, path, AppendLog, AppendLog);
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

        var serial = GetSelectedSerial();
        AppendLog($"> fastboot {(serial is null ? "" : $"-s {serial} ")}reboot {tag}");
        var result = await _fastboot.RebootAsync(serial, target, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void FastbootGetVarAll_Click(object sender, RoutedEventArgs e)
    {
        var serial = GetSelectedSerial();
        AppendLog($"> fastboot {(serial is null ? "" : $"-s {serial} ")}getvar all");
        var result = await _fastboot.GetVarAllAsync(serial, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void FastbootFlash_Click(object sender, RoutedEventArgs e)
    {
        var partition = GetSelectedPartition();
        if (string.IsNullOrWhiteSpace(partition))
        {
            AppendLog("Укажите имя раздела.");
            return;
        }

        var path = await FilePickerHelper.PickSingleFileAsync(".img", ".bin");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var confirmed = await ConfirmAsync(
            "Подтверждение прошивки",
            $"Прошить раздел '{partition}' файлом:\n{path}?",
            "Прошить");
        if (!confirmed)
        {
            AppendLog("Прошивка отменена.");
            return;
        }

        var serial = GetSelectedSerial();
        AppendLog($"> fastboot {(serial is null ? "" : $"-s {serial} ")}flash {partition} {path}");
        var result = await _fastboot.FlashPartitionAsync(serial, partition, path, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void FastbootBootImage_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".img");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var serial = GetSelectedSerial();
        AppendLog($"> fastboot {(serial is null ? "" : $"-s {serial} ")}boot {path}");
        var result = await _fastboot.BootImageAsync(serial, path, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void FastbootErase_Click(object sender, RoutedEventArgs e)
    {
        var partition = GetSelectedPartition();
        if (string.IsNullOrWhiteSpace(partition))
        {
            AppendLog("Укажите имя раздела.");
            return;
        }

        var confirmed = await ConfirmAsync(
            "Подтверждение очистки раздела",
            $"Вы действительно хотите стереть раздел '{partition}'? Это действие необратимо.",
            "Стереть");
        if (!confirmed)
        {
            AppendLog("Очистка отменена.");
            return;
        }

        var serial = GetSelectedSerial();
        AppendLog($"> fastboot {(serial is null ? "" : $"-s {serial} ")}erase {partition}");
        var result = await _fastboot.ErasePartitionAsync(serial, partition, AppendLog, AppendLog);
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
        var serial = GetSelectedSerial();

        AppendLog($"> {(isFastboot ? "fastboot" : "adb")} {(serial is null ? "" : $"-s {serial} ")}{raw}");
        var result = isFastboot
            ? await _fastboot.RunAsync(serial, args, AppendLog, AppendLog)
            : await _adb.RunAsync(serial, args, AppendLog, AppendLog);
        AppendLog($"Завершено (код {result.ExitCode}, {result.Duration.TotalMilliseconds:F0} мс)");
    }
}
