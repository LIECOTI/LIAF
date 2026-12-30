using System.Text;
using LIAF.Modules.AdbFastboot;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class HomePage : Page
{
    private readonly StringBuilder _log = new();
    private bool _initialized;

    public HomePage()
    {
        InitializeComponent();
        AppState.StateChanged += () => DispatcherQueue.TryEnqueue(ApplySnapshot);
        Loaded += async (_, _) =>
        {
            if (!_initialized)
            {
                _initialized = true;
                await RefreshAsync();
            }
        };
    }

    private void AppendLog(string line)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _log.AppendLine($"[{DateTime.Now:HH:mm:ss}] {line}");
            LogText.Text = _log.ToString();
            LogScroll.ChangeView(null, LogScroll.ScrollableHeight, null);
        });
    }

    private void ApplySnapshot()
    {
        var s = AppState.CurrentSnapshot;
        ValBrand.Text = s.Brand;
        ValStatus.Text = s.Status;
        ValModel.Text = s.Model;
        ValBl.Text = s.Bootloader;
        ValCode.Text = s.CodeName;
        ValSlot.Text = s.Slot;
        ValAndroid.Text = s.AndroidVersion;
        ValPlatform.Text = s.Platform;
        ValSerial.Text = s.Serial ?? "—";
        ValBuild.Text = s.BuildVersion;

        DeviceCombo.Items.Clear();
        var selIdx = -1;
        for (var i = 0; i < AppState.Devices.Count; i++)
        {
            var d = AppState.Devices[i];
            DeviceCombo.Items.Add(new ComboBoxItem { Content = $"{d.Serial} ({d.Mode})", Tag = d.Serial });
            if (d.Serial == AppState.SelectedSerial)
            {
                selIdx = i;
            }
        }
        DeviceCombo.SelectedIndex = selIdx;
    }

    private async Task RefreshAsync()
    {
        LoadingRing.IsActive = true;
        try
        {
            await AppState.RefreshAsync();
        }
        catch (Exception ex)
        {
            AppendLog(ex.Message);
        }
        finally
        {
            LoadingRing.IsActive = false;
        }
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void DeviceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DeviceCombo.SelectedItem is ComboBoxItem { Tag: string serial })
        {
            AppState.SelectedSerial = serial;
        }
    }

    private async void Reboot_Click(object sender, RoutedEventArgs e)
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
        var res = await AppState.Adb.RebootAsync(AppState.SelectedSerial, target, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void InstallApk_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".apk");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }
        AppendLog($"> adb install -r {path}");
        var res = await AppState.Adb.InstallApkAsync(AppState.SelectedSerial, path, false, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void Sideload_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".zip");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }
        AppendLog($"> adb sideload {path}");
        var res = await AppState.Adb.SideloadAsync(AppState.SelectedSerial, path, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void GetVarAll_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> fastboot getvar all");
        var res = await AppState.Fastboot.GetVarAllAsync(AppState.SelectedSerial, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }
}
