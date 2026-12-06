using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal sealed partial class LoggingSink(ILogger logger) : IPulseSink, IStatusSink, IControlSink, ITimeSink, IAnalogueClockStatus
{
    private readonly ILogger _logger = logger;

    public Task PositiveVoltageAsync() => Logged(LogPositiveVoltage);
    public Task NegativeVoltageAsync() => Logged(LogNegativeVoltage);
    public Task ZeroVoltageAsync() => Logged(LogZeroVoltage);
    public Task InitializeAsync(TimeOnly analogueStartTime) => Logged(() => LogInitialized(analogueStartTime));
    public Task CleanupAsync() => Logged(LogCleanedUp);
    public Task ConnectedAsync(ClockConnectedEvent connected) => Logged(() => LogConnected(connected.ClockName, connected.ServerVersion));
    public Task HeartbeatAsync(ClockHeartbeatEvent heartbeat) => Logged(() => LogHeartbeat(heartbeat.ServerTime));
    public Task StateChangedAsync(ClockStateEvent state) => Logged(() => LogState(state.State, state.StopReason, state.PauseReason));
    public Task ConfigurationChangedAsync(ClockConfigurationEvent configuration) => Logged(() => LogConfiguration(configuration.IsRealtime, configuration.Speed));
    public Task MessageChangedAsync(ClockMessageEvent message) => Logged(() => LogMessage(message.Text));
    public Task TimeChangedAsync(ClockTimeEvent time) => Logged(() => LogTime(time.Kind, time.Time.Weekday, time.Time.Time));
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

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to clock {ClockName}, server version {ServerVersion}.")]
    private partial void LogConnected(string clockName, string serverVersion);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Heartbeat, server time {ServerTime}.")]
    private partial void LogHeartbeat(DateTimeOffset serverTime);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clock state is \x1B[1m{State}\x1B[22m (stop reason {StopReason}, pause reason {PauseReason}).")]
    private partial void LogState(ClockState state, MeetingApp.Contracts.Models.StopReason? stopReason, MeetingApp.Contracts.Models.PauseReason? pauseReason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clock configuration: real time {IsRealtime}, speed {Speed}.")]
    private partial void LogConfiguration(bool isRealtime, double speed);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clock message: {Text}")]
    private partial void LogMessage(string text);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Kind} time {Weekday} {Time}.")]
    private partial void LogTime(TimeKind kind, MeetingApp.Contracts.Models.Weekday weekday, string time);

    [LoggerMessage(Level = LogLevel.Information, Message = "Analogue clocks started fast-forwarding.")]
    private partial void LogFastForwardStarted();

    [LoggerMessage(Level = LogLevel.Information, Message = "Analogue clocks stopped fast-forwarding.")]
    private partial void LogFastForwardStopped();
}
