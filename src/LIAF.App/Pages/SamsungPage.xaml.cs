using System.Text;
using LIAF.Modules.ProtocolCli;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class SamsungPage : Page
{
    private readonly SamsungFlashService _samsung = new();
    private readonly StringBuilder _log = new();

    public SamsungPage()
    {
        InitializeComponent();
        StatusText.Text = _samsung.IsHeimdallAvailable
            ? $"heimdall: {_samsung.HeimdallPath}"
            : "heimdall.exe missing (put in tools\\platform-tools or PATH)";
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
        LogOutput.Text = "Ready.";
    }

    private async void Detect_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> heimdall detect");
        var res = await _samsung.DetectAsync(AppendLog, AppendLog);
        if (!string.IsNullOrWhiteSpace(res.StandardError) && !res.IsSuccess)
        {
            AppendLog(res.StandardError.Trim());
        }
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void PrintPit_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> heimdall print-pit");
        var res = await _samsung.PrintPitAsync(AppendLog, AppendLog);
        if (!string.IsNullOrWhiteSpace(res.StandardError) && !res.IsSuccess)
        {
            AppendLog(res.StandardError.Trim());
        }
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void PickSlot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string slot })
        {
            return;
        }

        var path = await FilePickerHelper.PickSingleFileAsync(".tar", ".md5", ".lz4", ".img");
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var box = slot switch
        {
            "BL" => BoxBl,
            "AP" => BoxAp,
            "CP" => BoxCp,
            "CSC" => BoxCsc,
            _ => null
        };

        if (box is not null)
        {
            box.Text = path;
            AppendLog($"{slot}: {path}");
        }
    }
}
