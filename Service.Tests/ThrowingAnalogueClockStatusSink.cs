namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed class ThrowingAnalogueClockStatusSink : IPulseSink, IAnalogueClockStatus
{
    public Task PositiveVoltageAsync() => Task.CompletedTask;
    public Task NegativeVoltageAsync() => Task.CompletedTask;
    public Task ZeroVoltageAsync() => Task.CompletedTask;
    public Task AnalogueClocksAreFastForwardingAsync() => throw new InvalidOperationException("Fast-forward start failed.");
    public Task AnalogueClocksStoppedFastForwardingAsync() => throw new InvalidOperationException("Fast-forward stop failed.");
}
