using Microsoft.Extensions.Logging;

namespace PaperNexus.Tests;

// Keeps every entry as the log file would hold it: its message, then its exception.
internal sealed class RecordingLogger<T> : ILogger<T>
{
    public List<string> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var entry = $"{logLevel} | {formatter(state, exception)}";
        if (exception is not null)
            entry += Environment.NewLine + exception;
        lock (Entries)
            Entries.Add(entry);
    }
}
