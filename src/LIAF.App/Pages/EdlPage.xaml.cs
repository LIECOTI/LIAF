using System.Text;
using LIAF.Modules.ProtocolCli;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class EdlPage : Page
{
    private readonly EdlService _edl = new();
    private readonly StringBuilder _log = new();

    public EdlPage()
    {
        InitializeComponent();
        ScriptPathText.Text = _edl.IsAvailable
            ? $"edl.py найден: {_edl.ScriptPath}"
            : "edl.py не найден (ожидается в tools\\edl\\edl.py или sources\\edl\\edl.py)";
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

    private async void BrowseLoader_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".elf", ".mbn", ".bin");
        if (!string.IsNullOrWhiteSpace(path))
        {
            LoaderPathBox.Text = path;
            AppendLog($"Выбран лоадер: {path}");
        }
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        _log.Clear();
        LogOutput.Text = "Лог очищен.";
    }

    private async void PrintGpt_Click(object sender, RoutedEventArgs e)
    {
        var loader = LoaderPathBox.Text.Trim();
        AppendLog("> edl printgpt");
        var result = await _edl.PrintGptAsync(
            string.IsNullOrWhiteSpace(loader) ? null : loader,
            AppendLog,
            AppendLog);
        if (!string.IsNullOrWhiteSpace(result.StandardError) && !result.IsSuccess)
        {
            AppendLog(result.StandardError.Trim());
        }
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        var loader = LoaderPathBox.Text.Trim();
        AppendLog("> edl reset");
        var result = await _edl.ResetAsync(
            string.IsNullOrWhiteSpace(loader) ? null : loader,
            AppendLog,
            AppendLog);
        if (!string.IsNullOrWhiteSpace(result.StandardError) && !result.IsSuccess)
        {
            AppendLog(result.StandardError.Trim());
        }
        AppendLog($"Завершено (код {result.ExitCode})");
    }
}
