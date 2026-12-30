using System.Text;
using LIAF.Modules.ProtocolCli;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class FlashersPage : Page
{
    private readonly MtkService _mtk = new();
    private readonly SamsungFlashService _samsung = new();
    private readonly StringBuilder _log = new();

    public FlashersPage()
    {
        InitializeComponent();
        MtkPathText.Text = _mtk.IsAvailable
            ? $"mtk.py найден: {_mtk.ScriptPath}"
            : "mtk.py не найден (tools\\mtkclient или sources\\mtkclient)";
        HeimdallPathText.Text = _samsung.IsHeimdallAvailable
            ? $"heimdall найден: {_samsung.HeimdallPath}"
            : "heimdall.exe не найден (tools\\platform-tools или PATH)";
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

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        _log.Clear();
        LogOutput.Text = "Лог очищен.";
    }

    private async void MtkPrintGpt_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> mtk printgpt");
        var result = await _mtk.PrintGptAsync(AppendLog, AppendLog);
        if (!string.IsNullOrWhiteSpace(result.StandardError) && !result.IsSuccess)
        {
            AppendLog(result.StandardError.Trim());
        }
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void MtkReset_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> mtk reset");
        var result = await _mtk.ResetAsync(AppendLog, AppendLog);
        if (!string.IsNullOrWhiteSpace(result.StandardError) && !result.IsSuccess)
        {
            AppendLog(result.StandardError.Trim());
        }
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void SamsungDetect_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> heimdall detect");
        var result = await _samsung.DetectAsync(AppendLog, AppendLog);
        if (!string.IsNullOrWhiteSpace(result.StandardError) && !result.IsSuccess)
        {
            AppendLog(result.StandardError.Trim());
        }
        AppendLog($"Завершено (код {result.ExitCode})");
    }

    private async void SamsungPrintPit_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> heimdall print-pit");
        var result = await _samsung.PrintPitAsync(AppendLog, AppendLog);
        if (!string.IsNullOrWhiteSpace(result.StandardError) && !result.IsSuccess)
        {
            AppendLog(result.StandardError.Trim());
        }
        AppendLog($"Завершено (код {result.ExitCode})");
    }
}
