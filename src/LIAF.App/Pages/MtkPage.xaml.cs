using System.Text;
using LIAF.Modules.ProtocolCli;
using LIAF_App.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LIAF_App.Pages;

public sealed partial class MtkPage : Page
{
    private readonly MtkService _mtk = new();
    private readonly StringBuilder _log = new();

    public MtkPage()
    {
        InitializeComponent();
        StatusText.Text = _mtk.IsAvailable ? $"mtk.py: {_mtk.ScriptPath}" : "mtk.py missing";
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

    private async Task<bool> ConfirmAsync(string title, string content, string primaryButtonText)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            PrimaryButtonText = primaryButtonText,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async void PickFile_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".img", ".bin");
        if (!string.IsNullOrWhiteSpace(path))
        {
            FileBox.Text = path;
        }
    }

    private void ClearLog_Click(object sender, RoutedEventArgs e)
    {
        _log.Clear();
        LogOutput.Text = "Ready.";
    }

    private async void PrintGpt_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> mtk printgpt");
        var res = await _mtk.PrintGptAsync(AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> mtk reset");
        var res = await _mtk.ResetAsync(AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void Read_Click(object sender, RoutedEventArgs e)
    {
        var part = PartitionBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(part))
        {
            return;
        }

        var outPath = FileBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(outPath))
        {
            var dumpDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "Downloads",
                "LIAF",
                "mtk_dumps");
            Directory.CreateDirectory(dumpDir);
            outPath = Path.Combine(dumpDir, $"{part}.bin");
            FileBox.Text = outPath;
        }

        AppendLog($"> mtk r {part} {outPath}");
        var res = await _mtk.ReadPartitionAsync(part, outPath, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void Write_Click(object sender, RoutedEventArgs e)
    {
        var part = PartitionBox.Text.Trim();
        var file = FileBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(part) || string.IsNullOrWhiteSpace(file))
        {
            return;
        }

        if (!await ConfirmAsync("MTK Write", $"Write '{part}'?\n{file}", "Write"))
        {
            return;
        }

        AppendLog($"> mtk w {part} {file}");
        var res = await _mtk.WritePartitionAsync(part, file, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void Erase_Click(object sender, RoutedEventArgs e)
    {
        var part = PartitionBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(part))
        {
            return;
        }

        if (!await ConfirmAsync("MTK Erase", $"Erase '{part}'?", "Erase"))
        {
            return;
        }

        AppendLog($"> mtk e {part}");
        var res = await _mtk.ErasePartitionAsync(part, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void RunCustom_Click(object sender, RoutedEventArgs e)
    {
        var raw = CustomArgsBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return;
        }

        var args = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        AppendLog($"> mtk {raw}");
        var res = await _mtk.RunAsync(args, AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }
}
