using System.Device.Gpio;
using Microsoft.Extensions.Logging;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class RpiRelayBoardSinkTests : IDisposable
{
    private readonly TestGpioController _controller = new();
    private readonly RecordingLogger _logger = new();

    [TestMethod]
    public async Task PositivePulseThenZeroShortCircuitsWithBothRelaysHigh()
    {
        using var target = await CreateInitializedTargetAsync();

        await target.PositiveVoltageAsync();
        await target.ZeroVoltageAsync();

        Assert.AreSequenceEqual(new[]
        {
            new PinWrite(RpiRelayBoardSink.PositivePin, PinValue.Low),
            new PinWrite(RpiRelayBoardSink.NegativePin, PinValue.High),
            new PinWrite(RpiRelayBoardSink.PositivePin, PinValue.High),
        }, _controller.Writes.ToArray());
    }

    [TestMethod]
    public async Task NegativePulseThenZeroShortCircuitsWithBothRelaysLow()
    {
        using var target = await CreateInitializedTargetAsync();

        await target.NegativeVoltageAsync();
        await target.ZeroVoltageAsync();

        Assert.AreSequenceEqual(new[]
        {
            new PinWrite(RpiRelayBoardSink.PositivePin, PinValue.High),
            new PinWrite(RpiRelayBoardSink.NegativePin, PinValue.Low),
            new PinWrite(RpiRelayBoardSink.PositivePin, PinValue.Low),
        }, _controller.Writes.ToArray());
    }

    [TestMethod]
    public async Task RedGreenShowsGreenWhenStartedAndRedWhenStopped()
    {
        using var target = await CreateInitializedTargetAsync(ClockStoppedPinUse.RedGreen);

        await target.ClockIsStartedAsync();
        await target.ClockIsStoppedAsync();

        Assert.AreSequenceEqual(new[]
        {
            new PinWrite(RpiRelayBoardSink.ClockStoppedPin, PinValue.High),
            new PinWrite(RpiRelayBoardSink.ClockStoppedPin, PinValue.Low),
        }, _controller.Writes.ToArray());
    }

    [TestMethod]
    public async Task AlarmSwitchesRelayBrieflyWhenStopped()
    {
        using var target = await CreateInitializedTargetAsync(ClockStoppedPinUse.Alarm);

        await target.ClockIsStoppedAsync();

        Assert.AreSequenceEqual(new[]
        {
            new PinWrite(RpiRelayBoardSink.ClockStoppedPin, PinValue.High),
            new PinWrite(RpiRelayBoardSink.ClockStoppedPin, PinValue.Low),
        }, _controller.Writes.ToArray());
    }

    [TestMethod]
    public async Task WithoutOpenPinsNothingIsWrittenAndErrorIsLoggedOnce()
    {
        using var target = CreateTarget(ClockStoppedPinUse.RedGreen);

        await target.PositiveVoltageAsync();
        await target.ZeroVoltageAsync();
        await target.ClockIsStoppedAsync();

        Assert.IsEmpty(_controller.Writes);
        Assert.ContainsSingle(_logger.Entries.Where(e => e.Level == LogLevel.Error));
    }

    [TestMethod]
    public async Task CleanupClosesPins()
    {
        using var target = await CreateInitializedTargetAsync();

        await target.CleanupAsync();

        Assert.IsFalse(_controller.IsPinOpen(RpiRelayBoardSink.PositivePin));
        Assert.IsFalse(_controller.IsPinOpen(RpiRelayBoardSink.NegativePin));
        Assert.IsFalse(_controller.IsPinOpen(RpiRelayBoardSink.ClockStoppedPin));
    }

    public void Dispose() => _controller.Dispose();

    private RpiRelayBoardSink CreateTarget(ClockStoppedPinUse pinUse) => new(_controller, pinUse, new InstantTimeProvider(), _logger);

    private async Task<RpiRelayBoardSink> CreateInitializedTargetAsync(ClockStoppedPinUse pinUse = ClockStoppedPinUse.RedGreen)
    {
        var target = CreateTarget(pinUse);
        await target.InitializeAsync(new TimeOnly(6, 0));
        return target;
    }
}
