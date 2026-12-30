using System.Collections.ObjectModel;
using LIAF.Modules.FirmwareDownloader.Models;
using LIAF.Modules.FirmwareDownloader.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class DownloadsPage : Page
{
    private readonly XiaomiTrackerService _tracker = new();
    private readonly DirectDownloader _downloader = new();
    private IReadOnlyList<XiaomiFirmwareEntry> _allEntries = [];
    private readonly ObservableCollection<XiaomiFirmwareEntry> _results = [];
    private CancellationTokenSource? _downloadCts;
    private string? _expectedMd5;
    private string? _expectedUrl;

    public DownloadsPage()
    {
        InitializeComponent();
        ResultsList.ItemsSource = _results;
        Loaded += async (_, _) => await EnsureIndexLoadedAsync(forceRefresh: false);
    }

    private async Task EnsureIndexLoadedAsync(bool forceRefresh)
    {
        DownloadStatusText.Text = forceRefresh
            ? "Обновление базы miui-updates-tracker..."
            : "Загрузка локального кеша miui-updates-tracker...";

        try
        {
            _allEntries = await _tracker.LoadAsync(forceRefresh);
            DownloadStatusText.Text = $"База готова: {_allEntries.Count} записей. Сохранение в Загрузки\\LIAF.";
            ApplySearch();
        }
        catch (Exception ex)
        {
            DownloadStatusText.Text = $"Не удалось загрузить базу: {ex.Message}";
        }
    }

    private void ApplySearch()
    {
        var method = MethodFilter.SelectedIndex switch
        {
            1 => "Recovery",
            2 => "Fastboot",
            _ => null
        };

        _results.Clear();
        foreach (var entry in XiaomiTrackerService.Search(_allEntries, SearchBox.Text, methodFilter: method))
        {
            _results.Add(entry);
        }
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e) => ApplySearch();

    private async void RefreshIndexButton_Click(object sender, RoutedEventArgs e) =>
        await EnsureIndexLoadedAsync(forceRefresh: true);

    private void UseFirmwareLink_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: XiaomiFirmwareEntry entry })
        {
            return;
        }

        var mirror = (MirrorSelector.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "cdnorg.d.miui.com";
        var link = entry.GetLinkWithMirror(mirror);
        DirectUrlBox.Text = link;
        _expectedUrl = link;
        _expectedMd5 = string.IsNullOrWhiteSpace(entry.Md5) ? null : entry.Md5;
        DownloadStatusText.Text = $"Выбрано: {entry.Name} {entry.Version} (MD5: {entry.Md5})";
    }

    private async void DownloadButton_Click(object sender, RoutedEventArgs e)
    {
        var url = DirectUrlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            DownloadStatusText.Text = "Укажите корректную прямую ссылку (http/https).";
            return;
        }

        var fileName = Path.GetFileName(uri.LocalPath);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = $"firmware_{DateTime.Now:yyyyMMdd_HHmmss}.bin";
        }

        var downloadsFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads",
            "LIAF");
        var destination = Path.Combine(downloadsFolder, fileName);

        var expectedMd5 = string.Equals(url, _expectedUrl, StringComparison.OrdinalIgnoreCase)
            ? _expectedMd5
            : null;

        _downloadCts = new CancellationTokenSource();
        DownloadButton.IsEnabled = false;
        CancelDownloadButton.IsEnabled = true;

        var progress = new Progress<DownloadProgress>(p =>
        {
            var mb = p.BytesReceived / 1024d / 1024d;
            var speed = p.BytesPerSecond / 1024d / 1024d;
            if (p.Percentage is { } pct)
            {
                DownloadProgressBar.Value = pct;
                DownloadStatusText.Text = $"{mb:F1} МБ ({pct:F1}%) · {speed:F2} МБ/с → {destination}";
            }
            else
            {
                DownloadStatusText.Text = $"{mb:F1} МБ · {speed:F2} МБ/с → {destination}";
            }
        });

        try
        {
            await _downloader.DownloadAsync(url, destination, resumeIfExists: true, progress, _downloadCts.Token);

            if (!string.IsNullOrWhiteSpace(expectedMd5))
            {
                DownloadStatusText.Text = "Проверка контрольной суммы MD5...";
                var ok = await DirectDownloader.VerifyMd5Async(destination, expectedMd5, _downloadCts.Token);
                DownloadStatusText.Text = ok
                    ? $"Готово (MD5 совпал): {destination}"
                    : $"Внимание: MD5 не совпал! Ожидался {expectedMd5}. Файл: {destination}";
            }
            else
            {
                DownloadStatusText.Text = $"Готово: {destination}";
            }
        }
        catch (OperationCanceledException)
        {
            DownloadStatusText.Text = "Загрузка приостановлена (можно продолжить позже).";
        }
        catch (Exception ex)
        {
            DownloadStatusText.Text = $"Ошибка загрузки: {ex.Message}";
        }
        finally
        {
            DownloadButton.IsEnabled = true;
            CancelDownloadButton.IsEnabled = false;
            _downloadCts.Dispose();
            _downloadCts = null;
        }
    }

    private void CancelDownloadButton_Click(object sender, RoutedEventArgs e)
    {
        _downloadCts?.Cancel();
    }
}
