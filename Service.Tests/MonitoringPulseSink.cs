namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed class MonitoringPulseSink : IPulseSink, IStatusSink, IAnalogueClockStatus
{
    private readonly List<int> _voltages = [];

    public IReadOnlyList<int> Voltages => _voltages;
    public bool IsRunning { get; private set; }
    public bool IsCompleted { get; private set; }
    public int StoppedCount { get; private set; }
    public int FastForwardCount { get; private set; }

    public Task PositiveVoltageAsync() => Record(12);
    public Task NegativeVoltageAsync() => Record(-12);
    public Task ZeroVoltageAsync() => Record(0);

    public Task ClockIsStartedAsync()
    {
        IsRunning = true;
        return Task.CompletedTask;
    }

    public Task ClockIsStoppedAsync()
    {
        IsRunning = false;
        StoppedCount++;
        return Task.CompletedTask;
    }

    public Task SessionIsCompletedAsync()
    {
        IsCompleted = true;
        return Task.CompletedTask;
    }

    public Task AnalogueClocksAreFastForwardingAsync()
    {
        FastForwardCount++;
        return Task.CompletedTask;
    }

    public Task AnalogueClocksStoppedFastForwardingAsync() => Task.CompletedTask;

    private Task Record(int voltage)
    {
        _voltages.Add(voltage);
        return Task.CompletedTask;
    }
}
