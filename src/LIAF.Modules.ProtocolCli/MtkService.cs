using LIAF.Core.Abstractions;
using LIAF.Core.Models;
using LIAF.Core.Services;

namespace LIAF.Modules.ProtocolCli;

/// <summary>
/// Wrapper around the open-source bkerler/mtkclient CLI (GPL-3.0).
/// </summary>
public sealed class MtkService
{
    private readonly ICommandRunner _runner;
    private readonly string _pythonLauncher;
    private readonly string? _mtkScriptPath;

    public MtkService(
        ICommandRunner? runner = null,
        string? pythonLauncher = null,
        string? mtkScriptPath = null)
    {
        _runner = runner ?? new ProcessCommandRunner();
        _pythonLauncher = string.IsNullOrWhiteSpace(pythonLauncher)
            ? PythonToolLocator.GetPythonLauncher()
            : pythonLauncher;
        _mtkScriptPath = string.IsNullOrWhiteSpace(mtkScriptPath)
            ? PythonToolLocator.FindScript("mtkclient", "mtk.py")
            : mtkScriptPath;
    }

    public string? ScriptPath => _mtkScriptPath;
    public bool IsAvailable => !string.IsNullOrWhiteSpace(_mtkScriptPath) && File.Exists(_mtkScriptPath);

    public Task<ToolResult> PrintGptAsync(
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["printgpt"], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> ReadPartitionAsync(
        string partition,
        string outputPath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["r", partition, outputPath], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> WritePartitionAsync(
        string partition,
        string imagePath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["w", partition, imagePath], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> ErasePartitionAsync(
        string partition,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["e", partition], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> ResetAsync(
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["reset"], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> RunAsync(
        IReadOnlyList<string> mtkArgs,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable || _mtkScriptPath is null)
        {
            return Task.FromResult(new ToolResult(
                ExitCode: -1,
                StandardOutput: string.Empty,
                StandardError: "bkerler/mtkclient (mtk.py) не найден в tools\\mtkclient или sources\\mtkclient.",
                Duration: TimeSpan.Zero));
        }

        var args = new List<string> { _mtkScriptPath };
        args.AddRange(mtkArgs);

        var workingDir = Path.GetDirectoryName(_mtkScriptPath);
        return _runner.RunAsync(_pythonLauncher, args, onOutputLine, onErrorLine, workingDir, cancellationToken);
    }
}
