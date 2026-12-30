using LIAF.Modules.AdbFastboot;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed record AppListItem(string PackageName, bool IsSystem)
{
    public string TypeLabel => IsSystem ? "system" : "user";
}

public sealed partial class AppsPage : Page
{
    private List<AppListItem> _allApps = [];

    public AppsPage()
    {
        InitializeComponent();
    }

    private string? RequireSelectedPackage()
    {
        if (AppsList.SelectedItem is AppListItem item)
        {
            return item.PackageName;
        }
        Log("Select a package first.");
        return null;
    }

    private void Log(string msg)
    {
        LogText.Text = msg;
    }

    private async Task LoadAppsAsync()
    {
        if (string.IsNullOrWhiteSpace(AppState.SelectedSerial))
        {
            Log("No active ADB device.");
            return;
        }

        LoadingRing.IsActive = true;
        try
        {
            var list = await AppState.Apps.ListPackagesAsync(
                AppState.SelectedSerial,
                includeSystem: SystemToggle.IsOn);

            _allApps = list.Select(a => new AppListItem(a.PackageName, a.IsSystem)).ToList();
            ApplyFilter();
            Log($"Loaded {_allApps.Count} packages.");
        }
        catch (Exception ex)
        {
            Log($"Error: {ex.Message}");
        }
        finally
        {
            LoadingRing.IsActive = false;
        }
    }

    private void ApplyFilter()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var filtered = string.IsNullOrEmpty(query)
            ? _allApps
            : _allApps.Where(a => a.PackageName.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        AppsList.ItemsSource = filtered;
        CountText.Text = $"{filtered.Count} apps";
    }

    private async void Fetch_Click(object sender, RoutedEventArgs e) => await LoadAppsAsync();

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private async void SystemToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_allApps.Count > 0)
        {
            await LoadAppsAsync();
        }
    }

    private async void BrowseApk_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".apk");
        if (!string.IsNullOrWhiteSpace(path))
        {
            ApkPathBox.Text = path;
        }
    }

    private async void InstallApk_Click(object sender, RoutedEventArgs e)
    {
        var path = ApkPathBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(path))
        {
            path = await FilePickerHelper.PickSingleFileAsync(".apk");
            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }
            ApkPathBox.Text = path;
        }

        LoadingRing.IsActive = true;
        Log($"Installing {System.IO.Path.GetFileName(path)}...");
        try
        {
            var res = await AppState.Adb.InstallApkAsync(AppState.SelectedSerial, path);
            Log(res.IsSuccess ? $"Installed OK.\n{res.StandardOutput.Trim()}" : $"Failed: {res.StandardError.Trim()}\n{res.StandardOutput.Trim()}");
        }
        catch (Exception ex)
        {
            Log($"Error: {ex.Message}");
        }
        finally
        {
            LoadingRing.IsActive = false;
        }
    }

    private async void Run_Click(object sender, RoutedEventArgs e)
    {
        var pkg = RequireSelectedPackage();
        if (pkg is null) return;
        var res = await AppState.Apps.LaunchAsync(AppState.SelectedSerial, pkg);
        Log(res.IsSuccess ? $"Launched {pkg}." : $"Failed: {res.StandardError.Trim()} {res.StandardOutput.Trim()}");
    }

    private async void ForceStop_Click(object sender, RoutedEventArgs e)
    {
        var pkg = RequireSelectedPackage();
        if (pkg is null) return;
        var res = await AppState.Apps.ForceStopAsync(AppState.SelectedSerial, pkg);
        Log(res.IsSuccess ? $"Stopped {pkg}." : $"Failed: {res.StandardError.Trim()} {res.StandardOutput.Trim()}");
    }

    private async void ClearData_Click(object sender, RoutedEventArgs e)
    {
        var pkg = RequireSelectedPackage();
        if (pkg is null) return;
        var dialog = new ContentDialog
        {
            Title = "Clear app data?",
            Content = $"All data for {pkg} will be erased.",
            PrimaryButtonText = "Clear Data",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        var res = await AppState.Apps.ClearDataAsync(AppState.SelectedSerial, pkg);
        Log($"{pkg}: {res.StandardOutput.Trim()} {res.StandardError.Trim()}".Trim());
    }

    private async void Disable_Click(object sender, RoutedEventArgs e)
    {
        var pkg = RequireSelectedPackage();
        if (pkg is null) return;
        var res = await AppState.Apps.DisableAsync(AppState.SelectedSerial, pkg);
        Log($"{pkg}: {res.StandardOutput.Trim()} {res.StandardError.Trim()}".Trim());
    }

    private async void Enable_Click(object sender, RoutedEventArgs e)
    {
        var pkg = RequireSelectedPackage();
        if (pkg is null) return;
        var res = await AppState.Apps.EnableAsync(AppState.SelectedSerial, pkg);
        Log($"{pkg}: {res.StandardOutput.Trim()} {res.StandardError.Trim()}".Trim());
    }

    private async void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        var pkg = RequireSelectedPackage();
        if (pkg is null) return;
        var dialog = new ContentDialog
        {
            Title = "Uninstall package?",
            Content = $"Remove {pkg} for user 0?",
            PrimaryButtonText = "Uninstall",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        var res = await AppState.Apps.UninstallAsync(AppState.SelectedSerial, pkg);
        Log($"{pkg}: {res.StandardOutput.Trim()} {res.StandardError.Trim()}".Trim());
        if (res.IsSuccess)
        {
            await LoadAppsAsync();
        }
    }
}
