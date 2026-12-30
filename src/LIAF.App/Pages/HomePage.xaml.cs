using System.Collections.ObjectModel;
using LIAF.Core.Models;
using LIAF.Modules.AdbFastboot;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class HomePage : Page
{
    private readonly AdbService _adb = new();
    private readonly FastbootService _fastboot = new();
    private readonly ObservableCollection<DeviceInfo> _devices = [];

    public HomePage()
    {
        InitializeComponent();
        DevicesList.ItemsSource = _devices;
        AdbPathText.Text = _adb.AdbPath;
        FastbootPathText.Text = _fastboot.FastbootPath;
        Loaded += async (_, _) => await RefreshDevicesAsync();
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync();
    }

    private async Task RefreshDevicesAsync()
    {
        LoadingRing.IsActive = true;
        StatusInfoBar.IsOpen = false;
        _devices.Clear();

        try
        {
            var adbTask = _adb.GetDevicesAsync();
            var fastbootTask = _fastboot.GetDevicesAsync();
            await Task.WhenAll(adbTask, fastbootTask);

            foreach (var device in adbTask.Result)
            {
                _devices.Add(device);
            }

            foreach (var device in fastbootTask.Result)
            {
                _devices.Add(device);
            }

            EmptyStateText.Visibility = _devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            StatusInfoBar.Severity = InfoBarSeverity.Error;
            StatusInfoBar.Title = "Ошибка опроса устройств";
            StatusInfoBar.Message = ex.Message;
            StatusInfoBar.IsOpen = true;
            EmptyStateText.Visibility = Visibility.Visible;
        }
        finally
        {
            LoadingRing.IsActive = false;
        }
    }
}
