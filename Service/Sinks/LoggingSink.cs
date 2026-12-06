namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal sealed partial class LoggingSink(ILogger logger) : IPulseSink, IStatusSink, IControlSink, IAnalogueClockStatus
{
    private readonly ILogger _logger = logger;

    public Task PositiveVoltageAsync() => Logged(LogPositiveVoltage);
    public Task NegativeVoltageAsync() => Logged(LogNegativeVoltage);
    public Task ZeroVoltageAsync() => Logged(LogZeroVoltage);
    public Task InitializeAsync(TimeOnly analogueStartTime) => Logged(() => LogInitialized(analogueStartTime));
    public Task CleanupAsync() => Logged(LogCleanedUp);
    public Task ClockIsStartedAsync() => Logged(LogClockStarted);
    public Task ClockIsStoppedAsync() => Logged(LogClockStopped);
    public Task SessionIsCompletedAsync() => Logged(LogSessionCompleted);
    public Task AnalogueClocksAreFastForwardingAsync() => Logged(LogFastForwardStarted);
    public Task AnalogueClocksStoppedFastForwardingAsync() => Logged(LogFastForwardStopped);

    private static Task Logged(Action log)
    {
        log();
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[32mPositive voltage\x1B[39m\x1B[22m")]
    private partial void LogPositiveVoltage();

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[31mNegative voltage\x1B[39m\x1B[22m")]
    private partial void LogNegativeVoltage();

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[36mZero voltage\x1B[39m\x1B[22m")]
    private partial void LogZeroVoltage();

    [LoggerMessage(Level = LogLevel.Information, Message = "Initialized logging sink with analogue time {AnalogueTime}.")]
    private partial void LogInitialized(TimeOnly analogueTime);

    [LoggerMessage(Level = LogLevel.Information, Message = "Cleaned up logging sink.")]
    private partial void LogCleanedUp();

    [LoggerMessage(Level = LogLevel.Information, Message = "Clock was \x1B[1m\x1B[32mstarted\x1B[39m\x1B[22m.")]
    private partial void LogClockStarted();

    [LoggerMessage(Level = LogLevel.Information, Message = "Clock was \x1B[1m\x1B[31mstopped\x1B[39m\x1B[22m.")]
    private partial void LogClockStopped();

    [LoggerMessage(Level = LogLevel.Information, Message = "Session is \x1B[1m\x1B[31mcompleted\x1B[39m\x1B[22m.")]
    private partial void LogSessionCompleted();

    [LoggerMessage(Level = LogLevel.Information, Message = "Analogue clocks started fast-forwarding.")]
    private partial void LogFastForwardStarted();

    [LoggerMessage(Level = LogLevel.Information, Message = "Analogue clocks stopped fast-forwarding.")]
    private partial void LogFastForwardStopped();
}
