using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed class MonitoringPulseSink : IPulseSink, IControlSink, IStatusSink, ITimeSink, IAnalogueClockStatus
{
    private readonly List<int> _voltages = [];
    private readonly List<ClockEvent> _events = [];

    public IReadOnlyList<int> Voltages => _voltages;
    public IReadOnlyList<ClockEvent> Events => _events;
    public int FastForwardCount { get; private set; }

    public Task PositiveVoltageAsync() => Record(12);
    public Task NegativeVoltageAsync() => Record(-12);
    public Task ZeroVoltageAsync() => Record(0);
    public Task InitializeAsync(TimeOnly analogueStartTime) => Task.CompletedTask;
    public Task CleanupAsync() => Task.CompletedTask;
    public Task ConnectedAsync(ClockConnectedEvent connected) => Record(connected);
    public Task HeartbeatAsync(ClockHeartbeatEvent heartbeat) => Record(heartbeat);
    public Task StateChangedAsync(ClockStateEvent state) => Record(state);
    public Task ConfigurationChangedAsync(ClockConfigurationEvent configuration) => Record(configuration);
    public Task MessageChangedAsync(ClockMessageEvent message) => Record(message);
    public Task TimeChangedAsync(ClockTimeEvent time) => Record(time);
    public Task AnalogueClocksStoppedFastForwardingAsync() => Task.CompletedTask;

    public Task AnalogueClocksAreFastForwardingAsync()
    {
        FastForwardCount++;
        return Task.CompletedTask;
    }

    private Task Record(int voltage)
    {
        _voltages.Add(voltage);
        return Task.CompletedTask;
    }

    private Task Record(ClockEvent clockEvent)
    {
        _events.Add(clockEvent);
        return Task.CompletedTask;
    }
}
