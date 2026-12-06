namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed class FailingPulseSink : IPulseSink, IControlSink, IStatusSink, ITimeSink, IAnalogueClockStatus
{
    public Task PositiveVoltageAsync() => throw new InvalidOperationException(nameof(PositiveVoltageAsync));
    public Task NegativeVoltageAsync() => throw new InvalidOperationException(nameof(NegativeVoltageAsync));
    public Task ZeroVoltageAsync() => throw new InvalidOperationException(nameof(ZeroVoltageAsync));
    public Task InitializeAsync(TimeOnly analogueStartTime) => throw new InvalidOperationException(nameof(InitializeAsync));
    public Task CleanupAsync() => throw new InvalidOperationException(nameof(CleanupAsync));
    public Task ClockIsStartedAsync() => throw new InvalidOperationException(nameof(ClockIsStartedAsync));
    public Task ClockIsStoppedAsync() => throw new InvalidOperationException(nameof(ClockIsStoppedAsync));
    public Task SessionIsCompletedAsync() => throw new InvalidOperationException(nameof(SessionIsCompletedAsync));
    public Task TimeChangedAsync(TimeOnly time) => throw new InvalidOperationException(nameof(TimeChangedAsync));
    public Task AnalogueClocksAreFastForwardingAsync() => throw new InvalidOperationException(nameof(AnalogueClocksAreFastForwardingAsync));
    public Task AnalogueClocksStoppedFastForwardingAsync() => throw new InvalidOperationException(nameof(AnalogueClocksStoppedFastForwardingAsync));
}
