using Microsoft.Extensions.Logging.Abstractions;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
public partial class PulseGeneratorTests
{
    static PulseGeneratorSettings Settings => new()
    {
        FastForwardIntervalMilliseconds = 200,
        PulseDurationMilliseconds = 100,
        AnalogueClockStartTime = "06:00",
        SessionEndedIndicationSeconds = 1,
    };

    [TestMethod]
    public async Task StatusesNotAffectingClock()
    {
        var target = CreateTargetWithSinks(new FailingPulseSink());

        await target.Update(new() { IsUnavailable = true });
        await target.Update(new() { IsRealtime = true });
        await target.Update(new() { IsPaused = true });
        await target.Update(new() { Time = "06:00", IsRunning = true });
    }

    [TestMethod]
    public async Task RuningClockGeneratesPulses()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTargetWithSinks(sink);
        var time = "06:00".AsTimeOnly();
        var endTime = "06:06".AsTimeOnly();
        await target.Update(new() { IsRunning = true, Time = time.AsString() });
        while (time < endTime)
        {
            await Task.Delay(75, TestContext.CancellationToken);
            time = time.Add(TimeSpan.FromMinutes(1));
            await target.Update(new() { IsRunning = true, Time = time.AsString() });
        }
        Assert.AreEqual(12, sink.VoltageChanges.Count());
        CollectionAssert.AreEquivalent(
            sink.VoltageChanges.Select(vc => vc.Voltage).ToArray(),
            new[] { 12, 0, -12, 0, 12, 0, -12, 0, 12, 0, -12, 0 });
        Assert.AreEqual("06:06", target.AnalogueTime.AsString());
        Assert.AreEqual("06:06", target.ServerTime.AsString());
    }

    [TestMethod]
    public async Task TimeJumpCausesFastForward()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTargetWithSinks(sink);
        var newTime = "06:10".AsTimeOnly();
        await target.Update(new() { IsRunning = true, Time = newTime.AsString() });
        Assert.AreEqual("06:10", target.AnalogueTime.AsString());
        Assert.AreEqual("06:10", target.ServerTime.AsString());
        Assert.AreEqual(20, sink.VoltageChanges.Count());
    }

    [TestMethod]
    public async Task SessionComplete()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTargetWithSinks(sink);
        var newTime = "18:00".AsTimeOnly();
        await target.Update(new() { IsCompleted = true, Time = newTime.AsString() });
        Assert.IsTrue(sink.IsCompleted);

    }

    [TestMethod]
    public async Task TimeSinkGetsTwentyFourHourTime_WhenUsing12HourClock()
    {
        var sink = new MonitoringTimeSink();
        var settings = Settings;
        settings.Use12HourClock = true;
        var target = new PulseGenerator(settings, [sink], NullLogger.Instance, true, "06:00".AsTimeOnly(true));

        await target.Update(new() { IsRunning = true, Time = "18:00" });
        await target.Update(new() { IsRunning = true, Time = "18:00" });
        await target.Update(new() { IsRunning = true, Time = "18:01" });
        await target.Update(new() { IsUnavailable = true });
        await target.Update(new() { IsPaused = true, Time = "18:02" });

        CollectionAssert.AreEqual(
            new[] { new TimeOnly(18, 0), new TimeOnly(18, 1), new TimeOnly(18, 2) },
            sink.Times.ToArray());
        Assert.AreEqual("06:01", target.AnalogueTime.AsString());
    }

    [TestMethod]
    public async Task FailingFastForwardNotificationDoesNotStopOtherSinks()
    {
        var sink = new MonitoringPulseSink();
        var target = new PulseGenerator(Settings, [new ThrowingAnalogueClockStatusSink(), sink], NullLogger.Instance, true, "06:00".AsTimeOnly());

        await target.Update(new() { IsRunning = true, Time = "06:03" });

        Assert.AreEqual("06:03", target.AnalogueTime.AsString());
        Assert.HasCount(6, sink.VoltageChanges);
    }

    public static PulseGenerator CreateTargetWithSinks(IPulseSink sink) =>
            new(Settings, [sink, new LoggingSink(NullLogger.Instance)], NullLogger.Instance, true, "06:00".AsTimeOnly());

    public TestContext TestContext { get; set; }
}