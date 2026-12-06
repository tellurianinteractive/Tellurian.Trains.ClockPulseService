using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed class SwitchableFailingSink : IPulseSink, IControlSink
{
    public bool IsFailing { get; set; } = true;

    public Task PositiveVoltageAsync() => Task.CompletedTask;
    public Task NegativeVoltageAsync() => Task.CompletedTask;
    public Task ZeroVoltageAsync() => Task.CompletedTask;
    public Task InitializeAsync(TimeOnly analogueStartTime) => Task.CompletedTask;
    public Task CleanupAsync() => Task.CompletedTask;
    public Task HeartbeatAsync(ClockHeartbeatEvent heartbeat) =>
        IsFailing ? throw new InvalidOperationException(nameof(HeartbeatAsync)) : Task.CompletedTask;
}
