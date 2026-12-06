using System.Device.Gpio;
using System.Diagnostics.CodeAnalysis;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal sealed partial class RpiRelayBoardSink(IGpioController controller, ClockStoppedPinUse clockStoppedPinUse, TimeProvider timeProvider, ILogger logger)
    : IPulseSink, IStatusSink, IControlSink, IDisposable
{
    public const int ClockStoppedPin = 26;
    public const int PositivePin = 20;
    public const int NegativePin = 21;

    private static readonly TimeSpan VoltagePinDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan ClockStoppedAlarmDuration = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ClockStartedAlarmDuration = TimeSpan.FromSeconds(1);

    private readonly IGpioController _controller = controller;
    private readonly ClockStoppedPinUse _clockStoppedPinUse = clockStoppedPinUse;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger _logger = logger;
    private bool _shouldLogPinsNotOpen = true;
    private bool _isDisposed;
    private Polarity _lastKnownPolarity;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The sink owns the adapter and disposes it in Dispose.")]
    public RpiRelayBoardSink(ClockStoppedPinUse clockStoppedPinUse, TimeProvider timeProvider, ILogger logger)
        : this(new GpioControllerAdapter(), clockStoppedPinUse, timeProvider, logger)
    {
    }

    private enum Polarity
    {
        Negative = -1,
        Zero = 0,
        Positive = 1,
    }

    private bool ArePinsOpen =>
        !_isDisposed && _controller.IsPinOpen(ClockStoppedPin) && _controller.IsPinOpen(PositivePin) && _controller.IsPinOpen(NegativePin);

    public async Task PositiveVoltageAsync()
    {
        if (!ArePinsOpen)
        {
            LogPinsNotOpenOnce();
            return;
        }
        _controller.Write(PositivePin, PinValue.Low);
        _controller.Write(NegativePin, PinValue.High);
        await Task.Delay(VoltagePinDelay, _timeProvider);
        _lastKnownPolarity = Polarity.Positive;
    }

    public async Task NegativeVoltageAsync()
    {
        if (!ArePinsOpen)
        {
            LogPinsNotOpenOnce();
            return;
        }
        _controller.Write(PositivePin, PinValue.High);
        _controller.Write(NegativePin, PinValue.Low);
        await Task.Delay(VoltagePinDelay, _timeProvider);
        _lastKnownPolarity = Polarity.Negative;
    }

    public Task ZeroVoltageAsync()
    {
        if (ArePinsOpen)
        {
            ShortCircuitClock();
        }
        else
        {
            LogPinsNotOpenOnce();
        }
        _lastKnownPolarity = Polarity.Zero;
        return Task.CompletedTask;
    }

    public Task InitializeAsync(TimeOnly analogueStartTime)
    {
        _controller.OpenPin(ClockStoppedPin, PinMode.Output, PinValue.High);
        _controller.OpenPin(PositivePin, PinMode.Output, PinValue.High);
        _controller.OpenPin(NegativePin, PinMode.Output, PinValue.High);
        _shouldLogPinsNotOpen = false;
        LogStarted(nameof(RpiRelayBoardSink));
        return Task.CompletedTask;
    }

    public async Task CleanupAsync()
    {
        await ZeroVoltageAsync();
        _controller.ClosePin(ClockStoppedPin);
        _controller.ClosePin(PositivePin);
        _controller.ClosePin(NegativePin);
        LogStopped(nameof(RpiRelayBoardSink));
    }

    public Task ClockIsStartedAsync() => SignalClockStateAsync(PinValue.High, ClockStartedAlarmDuration);

    public Task ClockIsStoppedAsync() => SignalClockStateAsync(PinValue.Low, ClockStoppedAlarmDuration);

    public Task SessionIsCompletedAsync()
    {
        if (ArePinsOpen)
        {
            _controller.Write(ClockStoppedPin, PinValue.High);
        }
        else
        {
            LogPinsNotOpenOnce();
        }
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _isDisposed = true;
        _controller.Dispose();
    }

    private async Task SignalClockStateAsync(PinValue redGreenValue, TimeSpan alarmDuration)
    {
        if (!ArePinsOpen)
        {
            LogPinsNotOpenOnce();
            return;
        }
        if (_clockStoppedPinUse == ClockStoppedPinUse.Alarm)
        {
            _controller.Write(ClockStoppedPin, PinValue.High);
            await Task.Delay(alarmDuration, _timeProvider);
            _controller.Write(ClockStoppedPin, PinValue.Low);
        }
        else
        {
            _controller.Write(ClockStoppedPin, redGreenValue);
        }
    }

    private void ShortCircuitClock()
    {
        if (_lastKnownPolarity == Polarity.Negative) _controller.Write(PositivePin, PinValue.Low);
        else if (_lastKnownPolarity == Polarity.Positive) _controller.Write(PositivePin, PinValue.High);
    }

    private void LogPinsNotOpenOnce()
    {
        if (!_shouldLogPinsNotOpen) return;
        LogPinsNotOpen(nameof(RpiRelayBoardSink));
        _shouldLogPinsNotOpen = false;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Started {Sink}.")]
    private partial void LogStarted(string sink);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stopped {Sink}.")]
    private partial void LogStopped(string sink);

    [LoggerMessage(Level = LogLevel.Error, Message = "Pins are not opened on {Sink}.")]
    private partial void LogPinsNotOpen(string sink);
}
