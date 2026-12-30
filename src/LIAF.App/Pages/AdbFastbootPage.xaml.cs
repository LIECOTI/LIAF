using System.Text;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace LIAF_App.Pages;

public sealed partial class AdbFastbootPage : Page
{
    private readonly StringBuilder _log = new();

    public AdbFastbootPage()
    {
        InitializeComponent();
        ApplyModeAndLocale();
        AppSettings.SettingsChanged += () => DispatcherQueue.TryEnqueue(ApplyModeAndLocale);
    }

    private void ApplyModeAndLocale()
    {
        LblSideload.Text = LocalizationService.T("sideload_title");
        BtnSideload.Content = LocalizationService.T("sideload_button");

        var advVis = AppSettings.IsSimpleMode ? Visibility.Collapsed : Visibility.Visible;
        RowInitBoot.Visibility = advVis;
        RowVendorBoot.Visibility = advVis;
        RowDtbo.Visibility = advVis;
        RowVbmeta.Visibility = advVis;
        CustomFlashCard.Visibility = advVis;
        CommandBarCard.Visibility = advVis;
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

    private TextBox? GetPresetBox(string partition) => partition switch
    {
        "boot" => BoxBoot,
        "init_boot" => BoxInitBoot,
        "recovery" => BoxRecovery,
        "vendor_boot" => BoxVendorBoot,
        "dtbo" => BoxDtbo,
        "vbmeta" => BoxVbmeta,
        _ => null
    };

    private async Task<bool> ConfirmAsync(string title, string content, string primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async void PickSideload_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".zip");
        if (!string.IsNullOrWhiteSpace(path))
        {
            BoxSideload.Text = path;
        }
    }

    private async void Sideload_Click(object sender, RoutedEventArgs e)
    {
        var path = BoxSideload.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            path = await FilePickerHelper.PickSingleFileAsync(".zip") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(path)) return;
            BoxSideload.Text = path;
        }

        if (!await ConfirmAsync("ADB Sideload", $"Sideload package?\n{path}", "Sideload"))
        {
            return;
        }

        AppendLog($"> adb sideload {path}");
        var res = await AppState.Adb.SideloadAsync(AppState.SelectedSerial, path, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void PickPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string part } || GetPresetBox(part) is not { } box)
        {
            return;
        }

        var path = await FilePickerHelper.PickSingleFileAsync(".img", ".bin");
        if (!string.IsNullOrWhiteSpace(path))
        {
            box.Text = path;
        }
    }

    private async void FlashPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string part } || GetPresetBox(part) is not { } box)
        {
            return;
        }

        var path = box.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        if (!await ConfirmAsync("Flash", $"Flash '{part}'?\n{path}", "Flash"))
        {
            return;
        }

        AppendLog($"> fastboot flash {part} {path}");
        var res = await AppState.Fastboot.FlashPartitionAsync(AppState.SelectedSerial, part, path, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void PickCustom_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".img", ".bin");
        if (!string.IsNullOrWhiteSpace(path))
        {
            CustomFileBox.Text = path;
        }
    }

    private async void FlashCustom_Click(object sender, RoutedEventArgs e)
    {
        var part = CustomPartBox.Text.Trim();
        var path = CustomFileBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(part) || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        if (!await ConfirmAsync("Flash", $"Flash '{part}'?\n{path}", "Flash"))
        {
            return;
        }

        AppendLog($"> fastboot flash {part} {path}");
        var res = await AppState.Fastboot.FlashPartitionAsync(AppState.SelectedSerial, part, path, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void BootCustom_Click(object sender, RoutedEventArgs e)
    {
        var path = CustomFileBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            path = await FilePickerHelper.PickSingleFileAsync(".img") ?? string.Empty;
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }
            CustomFileBox.Text = path;
        }

        AppendLog($"> fastboot boot {path}");
        var res = await AppState.Fastboot.BootImageAsync(AppState.SelectedSerial, path, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void EraseCustom_Click(object sender, RoutedEventArgs e)
    {
        var part = CustomPartBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(part))
        {
            return;
        }

        if (!await ConfirmAsync("Erase", $"Erase '{part}'?", "Erase"))
        {
            return;
        }

        AppendLog($"> fastboot erase {part}");
        var res = await AppState.Fastboot.ErasePartitionAsync(AppState.SelectedSerial, part, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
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
        var res = isFastboot
            ? await AppState.Fastboot.RunAsync(AppState.SelectedSerial, args, AppendLog, AppendLog)
            : await AppState.Adb.RunAsync(AppState.SelectedSerial, args, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode} ({res.Duration.TotalMilliseconds:F0} ms)");
    }

    private void CopyLog_Click(object sender, RoutedEventArgs e)
    {
        var pkg = new DataPackage();
        pkg.SetText(LogOutput.Text);
        Clipboard.SetContent(pkg);
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        _log.Clear();
        LogOutput.Text = "Ready.";
    }
}
