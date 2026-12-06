using System.Diagnostics.CodeAnalysis;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;
using Tellurian.Trains.ClockPulseApp.Service.Settings;
using Tellurian.Trains.MeetingApp.Contracts;

namespace Tellurian.Trains.ClockPulseApp.Service;

// Turns Fastclock statuses into pulses and notifications to the sinks:
// one pulse when the clock is one minute ahead of the analogue clocks, fast-forward when further ahead.
internal sealed partial class PulseGenerator(
    PulseGeneratorSettings settings,
    IReadOnlyList<IPulseSink> sinks,
    CommandLineOptions startOptions,
    string analogueTimeFilePath,
    TimeProvider timeProvider,
    ILogger logger) : IAsyncDisposable
{
    public const string AnalogueTimeFileName = "AnalogueTime.txt";

    private const int MinimumMillisecondsAfterSetZero = 250;

    private readonly PulseGeneratorSettings _settings = settings;
    private readonly IReadOnlyList<IPulseSink> _sinks = sinks;
    private readonly CommandLineOptions _startOptions = startOptions;
    private readonly string _analogueTimeFilePath = analogueTimeFilePath;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger _logger = logger;
    private bool _isInitialized;
    private bool _canWriteFiles = true;
    private ClockStatus? _previous;
    private TimeOnly? _lastFastclockTime;

    public TimeOnly ServerTime { get; private set; }
    public TimeOnly AnalogueTime { get; private set; }
    public IEnumerable<string> InstalledSinksTypes => _sinks.Select(s => s.GetType().Name);

    private bool Use12Hour => _settings.Use12HourClock;
    private TimeSpan PulseDuration => TimeSpan.FromMilliseconds(_settings.PulseDurationMilliseconds);
    private TimeSpan ZeroDuration => TimeSpan.FromMilliseconds(
        Math.Max(MinimumMillisecondsAfterSetZero, _settings.FastForwardIntervalMilliseconds - _settings.PulseDurationMilliseconds));

    public async Task UpdateAsync(ClockStatus status, CancellationToken cancellationToken = default)
    {
        if (!_isInitialized) await InitializeAsync(cancellationToken);
        await HandleClockStartAndStopAsync(status, cancellationToken);
        await HandleTimeChangedAsync(status);
        if (AnalogueClockShouldNotMove(status)) return;

        if (!status.Time.TryAsTimeOnly(out var serverTime, Use12Hour))
        {
            LogInvalidServerTime(status.Time);
            return;
        }
        ServerTime = serverTime;
        if (AnalogueTime.IsInSyncWith(ServerTime, Use12Hour)) return;
        if (AnalogueTime.IsOneMinuteAfter(ServerTime, Use12Hour))
        {
            LogServerTime(ServerTime);
            AnalogueTime = await PulseOneMinuteAsync(AnalogueTime);
        }
        else
        {
            await FastForwardAsync(cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        LogDisposing(nameof(PulseGenerator));
        await NotifyAsync<IControlSink>(sink => sink.CleanupAsync(), "clean up");
        await NotifyAsync<IDisposable>(sink => { sink.Dispose(); return Task.CompletedTask; }, "dispose");
        await NotifyAsync<IAsyncDisposable>(sink => sink.DisposeAsync().AsTask(), "dispose");
        LogDisposed(nameof(PulseGenerator));
    }

    public override string ToString() => _settings.ToString();

    private static bool AnalogueClockShouldNotMove(ClockStatus status) =>
        status.IsUnavailable || status.IsRealtime || status.IsPaused || status.IsBreak || status.IsCompleted;

    private async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (_startOptions.ResetOnStart) await SaveAnalogueTimeAsync(_startOptions.RestartTime, cancellationToken);
        AnalogueTime = await ReadAnalogueTimeAsync(cancellationToken);
        await NotifyAsync<IControlSink>(sink => sink.InitializeAsync(AnalogueTime), "initialization");
        LogAnalogueTimeStart(AnalogueTime);
        _isInitialized = true;
    }

    private async Task HandleClockStartAndStopAsync(ClockStatus status, CancellationToken cancellationToken)
    {
        if (status.WasStopped(_previous))
        {
            if (_previous?.IsCompleted == true) return;
            await NotifyAsync<IStatusSink>(sink => sink.ClockIsStoppedAsync(), "clock stopped");
            if (status.IsCompleted)
            {
                await Task.Delay(TimeSpan.FromSeconds(_settings.SessionEndedIndicationSeconds), _timeProvider, cancellationToken);
                await NotifyAsync<IStatusSink>(sink => sink.SessionIsCompletedAsync(), "session completed");
            }
        }
        else if (status.WasStarted(_previous))
        {
            await NotifyAsync<IStatusSink>(sink => sink.ClockIsStartedAsync(), "clock started");
        }
        _previous = status;
    }

    private async Task HandleTimeChangedAsync(ClockStatus status)
    {
        if (status.IsUnavailable || !status.Time.TryAsTimeOnly(out var fastclockTime)) return;
        if (fastclockTime == _lastFastclockTime) return;
        _lastFastclockTime = fastclockTime;
        await NotifyAsync<ITimeSink>(sink => sink.TimeChangedAsync(fastclockTime), "time changed");
    }

    private async Task<TimeOnly> ReadAnalogueTimeAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_analogueTimeFilePath)) return _startOptions.RestartTime;
        try
        {
            var fileTime = await File.ReadAllTextAsync(_analogueTimeFilePath, cancellationToken);
            if (fileTime.TryAsTimeOnly(out var time, Use12Hour)) return time;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            LogAnalogueTimeNotRead(_analogueTimeFilePath, ex);
            return _startOptions.RestartTime;
        }
        LogUnreadableAnalogueTime(_analogueTimeFilePath, _startOptions.RestartTime);
        return _startOptions.RestartTime;
    }

    private async Task FastForwardAsync(CancellationToken cancellationToken)
    {
        LogFastForwarding(ServerTime);
        await NotifyAsync<IAnalogueClockStatus>(sink => sink.AnalogueClocksAreFastForwardingAsync(), "fast-forward start");
        while (!AnalogueTime.IsInSyncWith(ServerTime, Use12Hour) && !cancellationToken.IsCancellationRequested)
        {
            AnalogueTime = await PulseOneMinuteAsync(AnalogueTime);
        }
        await NotifyAsync<IAnalogueClockStatus>(sink => sink.AnalogueClocksStoppedFastForwardingAsync(), "fast-forward stop");
    }

    // Not cancellable: a pulse cut short may not move the clocks, and the saved analogue time would then be wrong.
    private async Task<TimeOnly> PulseOneMinuteAsync(TimeOnly analogueTime)
    {
        var isEvenMinute = analogueTime.Minute % 2 == 0;
        var positive = isEvenMinute == _settings.FlipPolarity;
        if (positive) await NotifyAsync<IPulseSink>(sink => sink.PositiveVoltageAsync(), "set positive");
        else await NotifyAsync<IPulseSink>(sink => sink.NegativeVoltageAsync(), "set negative");

        var updatedTime = analogueTime.AddOneMinute(Use12Hour);
        await SaveAnalogueTimeAsync(updatedTime, CancellationToken.None);
        LogAnalogueTimeUpdated(updatedTime);

        await Task.Delay(PulseDuration, _timeProvider);
        await NotifyAsync<IPulseSink>(sink => sink.ZeroVoltageAsync(), "set zero");
        await Task.Delay(ZeroDuration, _timeProvider);
        return updatedTime;
    }

    private async Task SaveAnalogueTimeAsync(TimeOnly time, CancellationToken cancellationToken)
    {
        if (!_canWriteFiles) return;
        try
        {
            await File.WriteAllTextAsync(_analogueTimeFilePath, time.AsString(), cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _canWriteFiles = false;
            LogAnalogueTimeNotSaved(_analogueTimeFilePath, ex);
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "One failing sink must not affect the others; every failure is logged.")]
    private async Task NotifyAsync<TSink>(Func<TSink, Task> action, string operation) where TSink : class
    {
        await Task.WhenAll(_sinks.OfType<TSink>().Select(NotifyOneAsync));

        async Task NotifyOneAsync(TSink sink)
        {
            try
            {
                await action(sink);
            }
            catch (Exception ex)
            {
                LogSinkFailed(sink.GetType().Name, operation, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Sink {Sink} faulted at {Operation}.")]
    private partial void LogSinkFailed(string sink, string operation, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Analogue time starting at {Time:HH:mm}.")]
    private partial void LogAnalogueTimeStart(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cannot interpret time in file {File}; using {Time:HH:mm}.")]
    private partial void LogUnreadableAnalogueTime(string file, TimeOnly time);

    [LoggerMessage(Level = LogLevel.Error, Message = "Cannot read analogue time from {File}.")]
    private partial void LogAnalogueTimeNotRead(string file, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Server time {Time} is not a valid HH:mm time; status ignored.")]
    private partial void LogInvalidServerTime(string? time);

    [LoggerMessage(Level = LogLevel.Error, Message = "Cannot write analogue time to {File}.")]
    private partial void LogAnalogueTimeNotSaved(string file, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[33mServer time: {Time:HH:mm}\x1B[39m\x1B[22m")]
    private partial void LogServerTime(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[33mStart fast forwarding to time: {Time:HH:mm}\x1B[39m\x1B[22m")]
    private partial void LogFastForwarding(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[33mUpdated analogue time: {Time:HH:mm}\x1B[39m\x1B[22m")]
    private partial void LogAnalogueTimeUpdated(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disposing {Component}...")]
    private partial void LogDisposing(string component);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disposed {Component}.")]
    private partial void LogDisposed(string component);
}
