using System.Diagnostics;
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
    private readonly string _loadersFolder;

    public EdlPage()
    {
        InitializeComponent();
        _loadersFolder = ResolveLoadersFolder();
        Directory.CreateDirectory(_loadersFolder);
        RescanLoaders();
    }

    private static string ResolveLoadersFolder()
    {
        var baseDir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var current = baseDir; current is not null; current = current.Parent)
        {
            var candidate = Path.Combine(current.FullName, "loaders");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        return Path.Combine(AppContext.BaseDirectory, "loaders");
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

    private string? GetSelectedLoader()
    {
        if (LoaderCombo.SelectedItem is ComboBoxItem { Tag: string tagPath } && !string.IsNullOrWhiteSpace(tagPath))
        {
            return tagPath;
        }

        var text = LoaderCombo.Text?.Trim();
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private void RescanLoaders()
    {
        Directory.CreateDirectory(_loadersFolder);
        LoaderCombo.Items.Clear();

        var extensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".elf", ".mbn", ".bin" };
        var files = Directory.EnumerateFiles(_loadersFolder, "*.*", SearchOption.AllDirectories)
            .Where(f => extensions.Contains(Path.GetExtension(f)))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var file in files)
        {
            var relative = Path.GetRelativePath(_loadersFolder, file);
            LoaderCombo.Items.Add(new ComboBoxItem { Content = relative, Tag = file });
        }

        var edlInfo = _edl.IsAvailable ? "edl.py OK" : "edl.py missing";
        StatusText.Text = $"{edlInfo} · {files.Count} loaders in {_loadersFolder}";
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

    private async void BrowseLoader_Click(object sender, RoutedEventArgs e)
    {
        var path = await FilePickerHelper.PickSingleFileAsync(".elf", ".mbn", ".bin");
        if (!string.IsNullOrWhiteSpace(path))
        {
            LoaderCombo.SelectedItem = null;
            LoaderCombo.Text = path;
        }
    }

    private void RescanLoaders_Click(object sender, RoutedEventArgs e) => RescanLoaders();

    private void OpenLoadersFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(_loadersFolder);
        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{_loadersFolder}\"",
            UseShellExecute = true
        });
    }

    private async void PickImage_Click(object sender, RoutedEventArgs e)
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
        AppendLog("> edl printgpt");
        var res = await _edl.PrintGptAsync(GetSelectedLoader(), AppendLog, AppendLog);
        if (!string.IsNullOrWhiteSpace(res.StandardError) && !res.IsSuccess)
        {
            AppendLog(res.StandardError.Trim());
        }
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        AppendLog("> edl reset");
        var res = await _edl.ResetAsync(GetSelectedLoader(), AppendLog, AppendLog);
        if (!string.IsNullOrWhiteSpace(res.StandardError) && !res.IsSuccess)
        {
            AppendLog(res.StandardError.Trim());
        }
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void ReadPartition_Click(object sender, RoutedEventArgs e)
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
                "edl_dumps");
            Directory.CreateDirectory(dumpDir);
            outPath = Path.Combine(dumpDir, $"{part}.bin");
            FileBox.Text = outPath;
        }

        AppendLog($"> edl r {part} {outPath}");
        var res = await _edl.ReadPartitionAsync(part, outPath, GetSelectedLoader(), AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void WritePartition_Click(object sender, RoutedEventArgs e)
    {
        var part = PartitionBox.Text.Trim();
        var file = FileBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(part) || string.IsNullOrWhiteSpace(file))
        {
            return;
        }

        if (!await ConfirmAsync("EDL Write", $"Write '{part}'?\n{file}", "Write"))
        {
            return;
        }

        AppendLog($"> edl w {part} {file}");
        var res = await _edl.WritePartitionAsync(part, file, GetSelectedLoader(), AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }

    private async void ErasePartition_Click(object sender, RoutedEventArgs e)
    {
        var part = PartitionBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(part))
        {
            return;
        }

        if (!await ConfirmAsync("EDL Erase", $"Erase '{part}'?", "Erase"))
        {
            return;
        }

        AppendLog($"> edl e {part}");
        var res = await _edl.ErasePartitionAsync(part, GetSelectedLoader(), AppendLog, AppendLog);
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
        AppendLog($"> edl {raw}");
        var res = await _edl.RunAsync(args, GetSelectedLoader(), AppendLog, AppendLog);
        AppendLog($"Exit {res.ExitCode}");
    }
}
