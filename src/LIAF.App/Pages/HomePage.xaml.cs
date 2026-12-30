using System.Text;
using LIAF.Core.Models;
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
        ValArch.Text = s.CpuArch;
        ValRes.Text = s.Resolution;
        ValSerial.Text = s.Serial ?? "—";
        ValDens.Text = s.Density;
        ValBuild.Text = s.BuildVersion;
        ValKernel.Text = s.Kernel;

        ValBatPct.Text = s.BatteryText;
        BatBar.Value = s.BatteryPercent;
        ValBatDetail.Text = s.BatteryDetail;

        ValStoPct.Text = s.StoragePercent > 0 ? $"{s.StoragePercent:0}%" : "—";
        StoBar.Value = s.StoragePercent;
        ValStoText.Text = s.StorageText;

        ValMemPct.Text = s.MemoryPercent > 0 ? $"{s.MemoryPercent:0}%" : "—";
        MemBar.Value = s.MemoryPercent;
        ValMemText.Text = s.MemoryText;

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

        var active = AppState.Devices.FirstOrDefault(d => d.Serial == AppState.SelectedSerial);
        var isFastboot = active?.Mode is DeviceMode.Fastboot or DeviceMode.Fastbootd;

        if (isFastboot)
        {
            var fbTarget = tag switch
            {
                "system" => FastbootRebootTarget.System,
                "recovery" => FastbootRebootTarget.Recovery,
                "bootloader" => FastbootRebootTarget.Bootloader,
                "fastboot" => FastbootRebootTarget.Fastbootd,
                _ => (FastbootRebootTarget?)null
            };

            if (fbTarget is null)
            {
                AppendLog($"'{tag}' is not supported by standard fastboot reboot.");
                return;
            }

            AppendLog($"> fastboot reboot {(tag == "system" ? "" : tag)}".Trim());
            var fbRes = await AppState.Fastboot.RebootAsync(AppState.SelectedSerial, fbTarget.Value, AppendLog, AppendLog);
            AppendLog($"Exit {fbRes.ExitCode}");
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

        AppendLog($"> adb reboot {(tag == "system" ? "" : tag)}".Trim());
        var res = await AppState.Adb.RebootAsync(AppState.SelectedSerial, target, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }
}
