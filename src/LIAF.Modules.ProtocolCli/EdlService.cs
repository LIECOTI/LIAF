using LIAF.Core.Abstractions;
using LIAF.Core.Models;
using LIAF.Core.Services;

namespace LIAF.Modules.ProtocolCli;

/// <summary>
/// Legal bring-your-own-loader wrapper around the open-source bkerler/edl CLI (GPL-3.0).
/// Does not bundle proprietary Firehose loaders or auth-bypass logic.
/// </summary>
public sealed class EdlService
{
    private readonly ICommandRunner _runner;
    private readonly string _pythonLauncher;
    private readonly string? _edlScriptPath;

    public EdlService(
        ICommandRunner? runner = null,
        string? pythonLauncher = null,
        string? edlScriptPath = null)
    {
        _runner = runner ?? new ProcessCommandRunner();
        _pythonLauncher = string.IsNullOrWhiteSpace(pythonLauncher)
            ? PythonToolLocator.GetPythonLauncher()
            : pythonLauncher;
        _edlScriptPath = string.IsNullOrWhiteSpace(edlScriptPath)
            ? PythonToolLocator.FindScript("edl", "edl.py")
            : edlScriptPath;
    }

    public string? ScriptPath => _edlScriptPath;
    public bool IsAvailable => !string.IsNullOrWhiteSpace(_edlScriptPath) && File.Exists(_edlScriptPath);

    public Task<ToolResult> PrintGptAsync(
        string? localLoaderPath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["printgpt"], localLoaderPath, onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> ReadPartitionAsync(
        string partition,
        string outputPath,
        string? localLoaderPath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["r", partition, outputPath], localLoaderPath, onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> WritePartitionAsync(
        string partition,
        string imagePath,
        string? localLoaderPath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["w", partition, imagePath], localLoaderPath, onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> ErasePartitionAsync(
        string partition,
        string? localLoaderPath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["e", partition], localLoaderPath, onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> ResetAsync(
        string? localLoaderPath,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(["reset"], localLoaderPath, onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> RunAsync(
        IReadOnlyList<string> edlArgs,
        string? localLoaderPath = null,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsAvailable || _edlScriptPath is null)
        {
            return Task.FromResult(new ToolResult(
                ExitCode: -1,
                StandardOutput: string.Empty,
                StandardError: "bkerler/edl (edl.py) не найден в tools\\edl или sources\\edl.",
                Duration: TimeSpan.Zero));
        }

        var args = new List<string> { _edlScriptPath };
        args.AddRange(edlArgs);

        if (!string.IsNullOrWhiteSpace(localLoaderPath))
        {
            args.Add($"--loader={localLoaderPath.Trim()}");
        }

        var workingDir = Path.GetDirectoryName(_edlScriptPath);
        return _runner.RunAsync(_pythonLauncher, args, onOutputLine, onErrorLine, workingDir, cancellationToken);
    }
}
