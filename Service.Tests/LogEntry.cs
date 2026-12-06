using Microsoft.Extensions.Logging;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
