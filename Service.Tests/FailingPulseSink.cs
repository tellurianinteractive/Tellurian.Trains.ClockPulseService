using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed class FailingPulseSink : IPulseSink, IControlSink, IStatusSink, ITimeSink, IAnalogueClockStatus
{
    public Task PositiveVoltageAsync() => throw new InvalidOperationException(nameof(PositiveVoltageAsync));
    public Task NegativeVoltageAsync() => throw new InvalidOperationException(nameof(NegativeVoltageAsync));
    public Task ZeroVoltageAsync() => throw new InvalidOperationException(nameof(ZeroVoltageAsync));
    public Task InitializeAsync(TimeOnly analogueStartTime) => throw new InvalidOperationException(nameof(InitializeAsync));
    public Task CleanupAsync() => throw new InvalidOperationException(nameof(CleanupAsync));
    public Task ConnectedAsync(ClockConnectedEvent connected) => throw new InvalidOperationException(nameof(ConnectedAsync));
    public Task HeartbeatAsync(ClockHeartbeatEvent heartbeat) => throw new InvalidOperationException(nameof(HeartbeatAsync));
    public Task StateChangedAsync(ClockStateEvent state) => throw new InvalidOperationException(nameof(StateChangedAsync));
    public Task ConfigurationChangedAsync(ClockConfigurationEvent configuration) => throw new InvalidOperationException(nameof(ConfigurationChangedAsync));
    public Task MessageChangedAsync(ClockMessageEvent message) => throw new InvalidOperationException(nameof(MessageChangedAsync));
    public Task TimeChangedAsync(ClockTimeEvent time) => throw new InvalidOperationException(nameof(TimeChangedAsync));
    public Task AnalogueClocksAreFastForwardingAsync() => throw new InvalidOperationException(nameof(AnalogueClocksAreFastForwardingAsync));
    public Task AnalogueClocksStoppedFastForwardingAsync() => throw new InvalidOperationException(nameof(AnalogueClocksStoppedFastForwardingAsync));
}
