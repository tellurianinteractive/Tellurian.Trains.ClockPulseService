using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

internal sealed class RecordingLogger : ILogger
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public IReadOnlyList<LogEntry> Entries => [.. _entries];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        _entries.Enqueue(new(logLevel, formatter(state, exception), exception));
}
