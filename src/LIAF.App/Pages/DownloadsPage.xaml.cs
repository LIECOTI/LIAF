using System.Collections.ObjectModel;
using LIAF.Modules.FirmwareDownloader.Models;
using LIAF.Modules.FirmwareDownloader.Services;
using LIAF_App.Helpers;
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
    private bool _loadedOnce;

    public DownloadsPage()
    {
        InitializeComponent();
        ResultsList.ItemsSource = _results;
        PopulateMirrors();
        AppSettings.SettingsChanged += () => DispatcherQueue.TryEnqueue(PopulateMirrors);
        Loaded += async (_, _) =>
        {
            if (!_loadedOnce)
            {
                _loadedOnce = true;
                await EnsureIndexLoadedAsync(forceRefresh: false);
            }
        };
    }

    private void PopulateMirrors()
    {
        MirrorSelector.Items.Clear();
        var rec = LocalizationService.T("recommended");
        var selectedIdx = 0;
        for (var i = 0; i < XiaomiFirmwareEntry.OfficialMirrors.Count; i++)
        {
            var host = XiaomiFirmwareEntry.OfficialMirrors[i];
            var display = i == 0 ? $"{host} ({rec})" : host;
            MirrorSelector.Items.Add(new ComboBoxItem { Content = display, Tag = host });
            if (string.Equals(host, AppSettings.Current.PreferredMirror, StringComparison.OrdinalIgnoreCase))
            {
                selectedIdx = i;
            }
        }
        MirrorSelector.SelectedIndex = selectedIdx;
    }

    private async Task EnsureIndexLoadedAsync(bool forceRefresh)
    {
        DownloadStatusText.Text = forceRefresh ? "Syncing..." : "Loading cache...";
        try
        {
            _allEntries = await Task.Run(() => _tracker.LoadAsync(forceRefresh));
            DownloadStatusText.Text = $"{_allEntries.Count} entries · Downloads\\LIAF";
            ApplySearch();
        }
        catch (Exception ex)
        {
            DownloadStatusText.Text = ex.Message;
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

        var matches = XiaomiTrackerService.Search(_allEntries, SearchBox.Text, methodFilter: method);
        _results.Clear();
        foreach (var entry in matches)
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

        var mirror = (MirrorSelector.SelectedItem as ComboBoxItem)?.Tag?.ToString()
            ?? XiaomiFirmwareEntry.RecommendedMirror;
        var link = entry.GetLinkWithMirror(mirror);
        DirectUrlBox.Text = link;
        _expectedUrl = link;
        _expectedMd5 = string.IsNullOrWhiteSpace(entry.Md5) ? null : entry.Md5;
        DownloadStatusText.Text = $"{entry.Name} {entry.Version} · MD5 {entry.Md5}";
    }

    private async void DownloadButton_Click(object sender, RoutedEventArgs e)
    {
        var url = DirectUrlBox.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            DownloadStatusText.Text = "Invalid URL";
            return;
        }

        var fileName = Path.GetFileName(uri.LocalPath);
        if (string.IsNullOrWhiteSpace(fileName))
        {
            fileName = $"firmware_{DateTime.Now:yyyyMMdd_HHmmss}.bin";
        }

        var destination = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads",
            "LIAF",
            fileName);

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
                DownloadStatusText.Text = $"{mb:F1} MB ({pct:F1}%) · {speed:F2} MB/s";
            }
            else
            {
                DownloadStatusText.Text = $"{mb:F1} MB · {speed:F2} MB/s";
            }
        });

        try
        {
            await _downloader.DownloadAsync(url, destination, resumeIfExists: true, progress, _downloadCts.Token);

            if (!string.IsNullOrWhiteSpace(expectedMd5))
            {
                DownloadStatusText.Text = "Checking MD5...";
                var ok = await DirectDownloader.VerifyMd5Async(destination, expectedMd5, _downloadCts.Token);
                DownloadStatusText.Text = ok
                    ? $"Done (MD5 OK): {destination}"
                    : $"MD5 mismatch (expected {expectedMd5}): {destination}";
            }
            else
            {
                DownloadStatusText.Text = $"Done: {destination}";
            }
        }
        catch (OperationCanceledException)
        {
            DownloadStatusText.Text = "Paused";
        }
        catch (Exception ex)
        {
            DownloadStatusText.Text = ex.Message;
        }
        finally
        {
            DownloadButton.IsEnabled = true;
            CancelDownloadButton.IsEnabled = false;
            _downloadCts.Dispose();
            _downloadCts = null;
        }
    }

    private void CancelDownloadButton_Click(object sender, RoutedEventArgs e) => _downloadCts?.Cancel();
}
