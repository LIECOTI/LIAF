using LIAF.Core.Abstractions;
using LIAF.Core.Models;
using LIAF.Core.Services;

namespace LIAF.Modules.ProtocolCli;

/// <summary>
/// Wrapper for open-source Samsung Download Mode CLI tools (Heimdall / Thor).
/// </summary>
public sealed class SamsungFlashService
{
    private readonly ICommandRunner _runner;
    private readonly string? _heimdallPath;

    public SamsungFlashService(ICommandRunner? runner = null, string? heimdallPath = null)
    {
        _runner = runner ?? new ProcessCommandRunner();
        _heimdallPath = string.IsNullOrWhiteSpace(heimdallPath)
            ? ToolLocator.FindPlatformTool(OperatingSystem.IsWindows() ? "heimdall.exe" : "heimdall")
            : heimdallPath;
    }

    public string? HeimdallPath => _heimdallPath;
    public bool IsHeimdallAvailable => !string.IsNullOrWhiteSpace(_heimdallPath) && File.Exists(_heimdallPath);

    public Task<ToolResult> DetectAsync(
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunHeimdallAsync(["detect"], onOutputLine, onErrorLine, cancellationToken);

    public Task<ToolResult> PrintPitAsync(
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default) =>
        RunHeimdallAsync(["print-pit"], onOutputLine, onErrorLine, cancellationToken);

    private Task<ToolResult> RunHeimdallAsync(
        IReadOnlyList<string> args,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsHeimdallAvailable || _heimdallPath is null)
        {
            return Task.FromResult(new ToolResult(
                ExitCode: -1,
                StandardOutput: string.Empty,
                StandardError: "heimdall.exe не найден (положите его в tools\\platform-tools или добавьте в PATH).",
                Duration: TimeSpan.Zero));
        }

        return _runner.RunAsync(_heimdallPath, args, onOutputLine, onErrorLine, cancellationToken: cancellationToken);
    }
}
