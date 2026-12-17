using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;
using Tellurian.Trains.ClockPulseApp.Service.Settings;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

// Passes the clock's events to the sinks, each change once, and drives the analogue clocks.
// The analogue clocks follow game time only, also while the clock is stopped: one pulse when game time is
// one minute ahead of them, fast-forward when further ahead. They run on their own loop, so a fast-forward
// never delays events to the other sinks.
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
    private readonly SemaphoreSlim _sinkLock = new(1, 1);
    private readonly ConcurrentDictionary<(string Sink, string Operation), bool> _failingSinkOperations = new();
    private readonly Channel<TimeOnly> _gameTimes = Channel.CreateBounded<TimeOnly>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = true,
    });
    private bool _canWriteFiles = true;
    private ClockConfigurationEvent? _configuration;
    private ClockStateEvent? _state;
    private ClockMessageEvent? _message;
    private ClockTimeEvent? _time;

    public TimeOnly LatestGameTime { get; private set; }
    public TimeOnly AnalogueTime { get; private set; }
    public IEnumerable<string> InstalledSinksTypes => _sinks.Select(s => s.GetType().Name);

    private bool Use12Hour => _settings.Use12HourClock;
    private TimeSpan PulseDuration => TimeSpan.FromMilliseconds(_settings.PulseDurationMilliseconds);
    private TimeSpan ZeroDuration => TimeSpan.FromMilliseconds(
        Math.Max(MinimumMillisecondsAfterSetZero, _settings.FastForwardIntervalMilliseconds - _settings.PulseDurationMilliseconds));

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_startOptions.ResetOnStart) await SaveAnalogueTimeAsync(_startOptions.RestartTime, cancellationToken);
        AnalogueTime = await ReadAnalogueTimeAsync(cancellationToken);
        await NotifyAsync<IControlSink>(sink => sink.InitializeAsync(AnalogueTime), "initialization");
        LogAnalogueTimeStart(AnalogueTime);
    }

    public async Task HandleAsync(ClockEvent clockEvent)
    {
        switch (clockEvent)
        {
            case ClockConnectedEvent connected:
                await NotifyAsync<IControlSink>(sink => sink.ConnectedAsync(connected), "connected");
                break;
            case ClockHeartbeatEvent heartbeat:
                await NotifyAsync<IControlSink>(sink => sink.HeartbeatAsync(heartbeat), "heartbeat");
                break;
            case ClockConfigurationEvent configuration when configuration != _configuration:
                _configuration = configuration;
                await NotifyAsync<IStatusSink>(sink => sink.ConfigurationChangedAsync(configuration), "configuration changed");
                break;
            case ClockStateEvent state when state != _state:
                _state = state;
                await NotifyAsync<IStatusSink>(sink => sink.StateChangedAsync(state), "state changed");
                break;
            case ClockMessageEvent message when message != _message:
                _message = message;
                await NotifyAsync<IStatusSink>(sink => sink.MessageChangedAsync(message), "message changed");
                break;
            case ClockTimeEvent time when time != _time:
                _time = time;
                await NotifyAsync<ITimeSink>(sink => sink.TimeChangedAsync(time), "time changed");
                if (time.Kind == TimeKind.Game) MoveAnalogueClocksTo(time.Time.Time);
                break;
        }
    }

    public async Task RunAnalogueClocksAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await foreach (var gameTime in _gameTimes.Reader.ReadAllAsync(cancellationToken))
            {
                await MoveAnalogueClocksAsync(gameTime, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    // Lets RunAnalogueClocksAsync finish the latest game time and then return.
    public void CompleteAnalogueClocks() => _gameTimes.Writer.TryComplete();

    public async ValueTask DisposeAsync()
    {
        LogDisposing(nameof(PulseGenerator));
        await NotifyAsync<IControlSink>(sink => sink.CleanupAsync(), "clean up");
        await NotifyAsync<IDisposable>(sink => { sink.Dispose(); return Task.CompletedTask; }, "dispose");
        await NotifyAsync<IAsyncDisposable>(sink => sink.DisposeAsync().AsTask(), "dispose");
        _sinkLock.Dispose();
        LogDisposed(nameof(PulseGenerator));
    }

    public override string ToString() => _settings.ToString();

    private void MoveAnalogueClocksTo(string time)
    {
        if (time.TryAsTimeOnly(out var gameTime, Use12Hour)) _gameTimes.Writer.TryWrite(gameTime);
        else LogInvalidGameTime(time);
    }

    private async Task MoveAnalogueClocksAsync(TimeOnly gameTime, CancellationToken cancellationToken)
    {
        LatestGameTime = gameTime;
        if (AnalogueTime.IsInSyncWith(LatestGameTime, Use12Hour)) return;
        if (AnalogueTime.IsOneMinuteAfter(LatestGameTime, Use12Hour))
        {
            LogGameTime(LatestGameTime);
            AnalogueTime = await PulseOneMinuteAsync(AnalogueTime);
        }
        else
        {
            await FastForwardAsync(cancellationToken);
        }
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

    // Takes newer game times while fast-forwarding, so the analogue clocks end at the latest one.
    private async Task FastForwardAsync(CancellationToken cancellationToken)
    {
        LogFastForwarding(LatestGameTime);
        await NotifyAsync<IAnalogueClockStatus>(sink => sink.AnalogueClocksAreFastForwardingAsync(), "fast-forward start");
        while (!cancellationToken.IsCancellationRequested)
        {
            while (_gameTimes.Reader.TryRead(out var newer)) LatestGameTime = newer;
            if (AnalogueTime.IsInSyncWith(LatestGameTime, Use12Hour)) break;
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

    // Writes a temporary file and renames it over the saved one, so a power loss during the write leaves either
    // the old or the new time, never an empty file. No flush to disk: that would add a write at every pulse,
    // and ext4 already writes a renamed file's data before the rename itself.
    private async Task SaveAnalogueTimeAsync(TimeOnly time, CancellationToken cancellationToken)
    {
        if (!_canWriteFiles) return;
        var temporaryFilePath = $"{_analogueTimeFilePath}.tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryFilePath, time.AsString(), cancellationToken);
            File.Move(temporaryFilePath, _analogueTimeFilePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _canWriteFiles = false;
            LogAnalogueTimeNotSaved(_analogueTimeFilePath, ex);
        }
    }

    // Calls the sinks one notification at a time: event handling and the analogue clock loop run concurrently,
    // and a sink must not get overlapping calls. A failure is logged the first time only, until the same call works
    // again: a broken sink would otherwise log at every pulse.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "One failing sink must not affect the others; every failure is logged.")]
    private async Task NotifyAsync<TSink>(Func<TSink, Task> action, string operation) where TSink : class
    {
        await _sinkLock.WaitAsync();
        try
        {
            await Task.WhenAll(_sinks.OfType<TSink>().Select(NotifyOneAsync));
        }
        finally
        {
            _sinkLock.Release();
        }

        async Task NotifyOneAsync(TSink sink)
        {
            var key = (Sink: sink.GetType().Name, Operation: operation);
            try
            {
                await action(sink);
                if (_failingSinkOperations.TryRemove(key, out _)) LogSinkRecovered(key.Sink, operation);
            }
            catch (Exception ex)
            {
                if (_failingSinkOperations.TryAdd(key, true)) LogSinkFailed(key.Sink, operation, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Sink {Sink} faulted at {Operation}; further failures of this call are not logged until it works again.")]
    private partial void LogSinkFailed(string sink, string operation, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Sink {Sink} works again at {Operation}.")]
    private partial void LogSinkRecovered(string sink, string operation);

    [LoggerMessage(Level = LogLevel.Information, Message = "Analogue time starting at {Time:HH:mm}.")]
    private partial void LogAnalogueTimeStart(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Cannot interpret time in file {File}; using {Time:HH:mm}.")]
    private partial void LogUnreadableAnalogueTime(string file, TimeOnly time);

    [LoggerMessage(Level = LogLevel.Error, Message = "Cannot read analogue time from {File}.")]
    private partial void LogAnalogueTimeNotRead(string file, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Game time {Time} is not a valid HH:mm time; ignored.")]
    private partial void LogInvalidGameTime(string? time);

    [LoggerMessage(Level = LogLevel.Error, Message = "Cannot write analogue time to {File}.")]
    private partial void LogAnalogueTimeNotSaved(string file, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[33mGame time: {Time:HH:mm}\x1B[39m\x1B[22m")]
    private partial void LogGameTime(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[33mStart fast forwarding to time: {Time:HH:mm}\x1B[39m\x1B[22m")]
    private partial void LogFastForwarding(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Information, Message = "\x1B[1m\x1B[33mUpdated analogue time: {Time:HH:mm}\x1B[39m\x1B[22m")]
    private partial void LogAnalogueTimeUpdated(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disposing {Component}...")]
    private partial void LogDisposing(string component);

    [LoggerMessage(Level = LogLevel.Information, Message = "Disposed {Component}.")]
    private partial void LogDisposed(string component);
}
