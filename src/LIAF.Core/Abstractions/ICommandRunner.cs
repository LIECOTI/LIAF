using LIAF.Core.Models;

namespace LIAF.Core.Abstractions;

public interface ICommandRunner
{
    Task<ToolResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        string? workingDirectory = null,
        CancellationToken cancellationToken = default);
}
