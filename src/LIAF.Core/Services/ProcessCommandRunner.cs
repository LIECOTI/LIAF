using System.Diagnostics;
using System.Text;
using LIAF.Core.Abstractions;
using LIAF.Core.Models;

namespace LIAF.Core.Services;

public sealed class ProcessCommandRunner : ICommandRunner
{
    public async Task<ToolResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        string? workingDirectory = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            psi.WorkingDirectory = workingDirectory;
        }

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        process.Start();

        var readOut = PumpAsync(process.StandardOutput, stdout, onOutputLine, cancellationToken);
        var readErr = PumpAsync(process.StandardError, stderr, onErrorLine, cancellationToken);

        try
        {
            await Task.WhenAll(readOut, readErr, process.WaitForExitAsync(cancellationToken))
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Best-effort process cleanup on cancellation.
            }

            throw;
        }

        sw.Stop();
        return new ToolResult(process.ExitCode, stdout.ToString(), stderr.ToString(), sw.Elapsed);
    }

    private static async Task PumpAsync(
        StreamReader reader,
        StringBuilder buffer,
        Action<string>? callback,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            lock (buffer)
            {
                buffer.AppendLine(line);
            }

            callback?.Invoke(line);
        }
    }
}
