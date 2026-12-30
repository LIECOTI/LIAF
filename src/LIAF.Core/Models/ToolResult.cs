namespace LIAF.Core.Models;

public enum LogLevel
{
    Debug,
    Info,
    Warning,
    Error
}

public sealed record LogEntry(
    DateTimeOffset Timestamp,
    LogLevel Level,
    string Source,
    string Message)
{
    public override string ToString() =>
        $"[{Timestamp:HH:mm:ss}] [{Level}] [{Source}] {Message}";
}

public sealed record ToolResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    TimeSpan Duration)
{
    public bool IsSuccess => ExitCode == 0;
}
