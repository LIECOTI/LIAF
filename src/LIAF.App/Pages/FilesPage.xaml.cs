using LIAF.Modules.AdbFastboot;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace LIAF_App.Pages;

public sealed partial class FilesPage : Page
{
    private string _currentPath = "/sdcard";

    public FilesPage()
    {
        InitializeComponent();
    }

    private void Log(string msg) => LogText.Text = msg;

    private async Task LoadDirectoryAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(AppState.SelectedSerial))
        {
            Log("No active ADB device.");
            return;
        }

        _currentPath = FileManagerService.NormalizePath(path);
        PathBox.Text = _currentPath;
        LoadingRing.IsActive = true;
        try
        {
            var items = await AppState.Files.ListDirectoryAsync(AppState.SelectedSerial, _currentPath);
            EntriesList.ItemsSource = items;
            Log($"{_currentPath} ({items.Count} items)");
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

    private async void QuickAccess_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string path)
        {
            await LoadDirectoryAsync(path);
        }
    }

    private async void Go_Click(object sender, RoutedEventArgs e) =>
        await LoadDirectoryAsync(PathBox.Text ?? "/sdcard");

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await LoadDirectoryAsync(_currentPath);

    private async void Up_Click(object sender, RoutedEventArgs e)
    {
        var trimmed = _currentPath.TrimEnd('/');
        if (string.IsNullOrEmpty(trimmed) || trimmed == "/")
        {
            await LoadDirectoryAsync("/");
            return;
        }
        var idx = trimmed.LastIndexOf('/');
        var parent = idx <= 0 ? "/" : trimmed[..idx];
        await LoadDirectoryAsync(parent);
    }

    private async void EntriesList_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (EntriesList.SelectedItem is RemoteFileEntry entry && entry.IsDirectory)
        {
            await LoadDirectoryAsync(entry.FullPath);
        }
    }

    private async void Push_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(AppState.SelectedSerial))
        {
            Log("No active ADB device.");
            return;
        }

        var local = await FilePickerHelper.PickSingleFileAsync();
        if (string.IsNullOrWhiteSpace(local)) return;

        LoadingRing.IsActive = true;
        Log($"Pushing {System.IO.Path.GetFileName(local)} -> {_currentPath}...");
        try
        {
            var res = await AppState.Files.PushAsync(AppState.SelectedSerial, local, _currentPath);
            Log(res.IsSuccess ? $"Pushed OK. {res.StandardOutput.Trim()}" : $"Failed: {res.StandardError.Trim()} {res.StandardOutput.Trim()}");
            if (res.IsSuccess)
            {
                await LoadDirectoryAsync(_currentPath);
            }
        }
        finally
        {
            LoadingRing.IsActive = false;
        }
    }

    private async void Pull_Click(object sender, RoutedEventArgs e)
    {
        if (EntriesList.SelectedItem is not RemoteFileEntry entry)
        {
            Log("Select a file or folder first.");
            return;
        }
        if (App.MainWindow is null) return;

        var picker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.Downloads
        };
        picker.FileTypeFilter.Add("*");
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));

        var folder = await picker.PickSingleFolderAsync();
        if (folder is null) return;

        LoadingRing.IsActive = true;
        Log($"Pulling {entry.FullPath} -> {folder.Path}...");
        try
        {
            var res = await AppState.Files.PullAsync(AppState.SelectedSerial, entry.FullPath, folder.Path);
            Log(res.IsSuccess ? $"Pulled OK. {res.StandardOutput.Trim()}" : $"Failed: {res.StandardError.Trim()} {res.StandardOutput.Trim()}");
        }
        finally
        {
            LoadingRing.IsActive = false;
        }
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (EntriesList.SelectedItem is not RemoteFileEntry entry)
        {
            Log("Select a file or folder first.");
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Delete from device?",
            Content = $"Permanently delete {entry.FullPath}?",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        var res = await AppState.Files.DeleteAsync(AppState.SelectedSerial, entry.FullPath, entry.IsDirectory);
        Log(res.IsSuccess ? $"Deleted {entry.Name}." : $"Failed: {res.StandardError.Trim()} {res.StandardOutput.Trim()}");
        if (res.IsSuccess)
        {
            await LoadDirectoryAsync(_currentPath);
        }
    }
}
