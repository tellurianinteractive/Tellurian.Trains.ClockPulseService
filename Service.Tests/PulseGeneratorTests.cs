using Microsoft.Extensions.Logging;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;
using Tellurian.Trains.ClockPulseApp.Service.Settings;
using Tellurian.Trains.MeetingApp.Contracts;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class PulseGeneratorTests(TestContext testContext) : IDisposable
{
    private static readonly TimeOnly SixOClock = new(6, 0);

    private static readonly PulseGeneratorSettings Settings = new()
    {
        FastForwardIntervalMilliseconds = 200,
        PulseDurationMilliseconds = 100,
        AnalogueClockStartTime = "06:00",
        SessionEndedIndicationSeconds = 1,
    };

    private readonly string _analogueTimeFile = Path.Combine(Path.GetTempPath(), $"AnalogueTime-{Guid.NewGuid():N}.txt");
    private readonly RecordingLogger _logger = new();

    [TestMethod]
    public async Task StatusesThatMustNotMoveClocksGiveNoPulses()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await target.UpdateAsync(new() { IsUnavailable = true }, testContext.CancellationToken);
        await target.UpdateAsync(new() { IsRealtime = true, Time = "10:00" }, testContext.CancellationToken);
        await target.UpdateAsync(new() { IsPaused = true, Time = "10:00" }, testContext.CancellationToken);
        await target.UpdateAsync(new() { IsBreak = true, Time = "10:00" }, testContext.CancellationToken);
        await target.UpdateAsync(new() { IsRunning = true, Time = "06:00" }, testContext.CancellationToken);

        Assert.IsEmpty(sink.Voltages);
    }

    [TestMethod]
    public async Task RunningClockGivesOnePulsePerMinuteWithAlternatingPolarity()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        foreach (var time in new[] { "06:00", "06:01", "06:02", "06:03" })
        {
            await target.UpdateAsync(Running(time), testContext.CancellationToken);
        }

        Assert.AreSequenceEqual(new[] { -12, 0, 12, 0, -12, 0 }, sink.Voltages.ToArray());
        Assert.AreEqual(0, sink.FastForwardCount);
        Assert.AreEqual(new TimeOnly(6, 3), target.AnalogueTime);
    }

    [TestMethod]
    public async Task FlipPolarityReversesPulses()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink, Settings with { FlipPolarity = true });

        await target.UpdateAsync(Running("06:00"), testContext.CancellationToken);
        await target.UpdateAsync(Running("06:01"), testContext.CancellationToken);
        await target.UpdateAsync(Running("06:02"), testContext.CancellationToken);

        Assert.AreSequenceEqual(new[] { 12, 0, -12, 0 }, sink.Voltages.ToArray());
    }

    [TestMethod]
    public async Task TimeJumpFastForwardsAnalogueClocks()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await target.UpdateAsync(Running("06:10"), testContext.CancellationToken);

        Assert.AreEqual(new TimeOnly(6, 10), target.AnalogueTime);
        Assert.HasCount(20, sink.Voltages);
        Assert.AreEqual(1, sink.FastForwardCount);
    }

    [TestMethod]
    public async Task TwelveHourClockStepsFrom1259To1WithOnePulse()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink, Settings with { Use12HourClock = true }, new(ResetOnStart: true, new TimeOnly(12, 59)));

        await target.UpdateAsync(Running("12:59"), testContext.CancellationToken);
        await target.UpdateAsync(Running("13:00"), testContext.CancellationToken);

        Assert.HasCount(2, sink.Voltages);
        Assert.AreEqual(0, sink.FastForwardCount);
        Assert.AreEqual(new TimeOnly(1, 0), target.AnalogueTime);
    }

    [TestMethod]
    public async Task CompletedSessionIsIndicatedAfterStop()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await target.UpdateAsync(Running("06:00"), testContext.CancellationToken);
        await target.UpdateAsync(new() { IsCompleted = true, Time = "06:00" }, testContext.CancellationToken);
        await target.UpdateAsync(new() { IsCompleted = true, Time = "06:00" }, testContext.CancellationToken);

        Assert.IsFalse(sink.IsRunning);
        Assert.IsTrue(sink.IsCompleted);
        Assert.AreEqual(1, sink.StoppedCount);
    }

    [TestMethod]
    public async Task TimeSinkGetsTwentyFourHourTimeWhenUsing12HourClock()
    {
        var sink = new MonitoringTimeSink();
        var target = CreateTarget(sink, Settings with { Use12HourClock = true });

        await target.UpdateAsync(Running("18:00"), testContext.CancellationToken);
        await target.UpdateAsync(Running("18:00"), testContext.CancellationToken);
        await target.UpdateAsync(Running("18:01"), testContext.CancellationToken);
        await target.UpdateAsync(new() { IsUnavailable = true }, testContext.CancellationToken);
        await target.UpdateAsync(new() { IsPaused = true, Time = "18:02" }, testContext.CancellationToken);

        Assert.AreSequenceEqual(new[] { new TimeOnly(18, 0), new TimeOnly(18, 1), new TimeOnly(18, 2) }, sink.Times.ToArray());
        Assert.AreEqual(new TimeOnly(6, 1), target.AnalogueTime);
    }

    [TestMethod]
    public async Task FailingSinkDoesNotStopOtherSinksAndIsLogged()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget([new FailingPulseSink(), sink]);

        await target.UpdateAsync(Running("06:03"), testContext.CancellationToken);
        await target.UpdateAsync(new() { IsPaused = true, Time = "06:03" }, testContext.CancellationToken);

        Assert.AreEqual(new TimeOnly(6, 3), target.AnalogueTime);
        Assert.HasCount(6, sink.Voltages);
        Assert.AreEqual(1, sink.StoppedCount);
        var failures = _logger.Entries.Where(e => e.Level == LogLevel.Error && e.Exception is InvalidOperationException).ToList();
        Assert.IsGreaterThanOrEqualTo(5, failures.Count, "Initialization, fast-forward, pulses and stop should each log the failing sink.");
    }

    [TestMethod]
    public async Task AnalogueTimeIsRememberedAfterRestart()
    {
        var first = CreateTarget(new MonitoringPulseSink());
        await first.UpdateAsync(Running("06:03"), testContext.CancellationToken);

        var sink = new MonitoringPulseSink();
        var restarted = CreateTarget(sink, Settings, new(ResetOnStart: false, SixOClock));
        await restarted.UpdateAsync(Running("06:03"), testContext.CancellationToken);

        Assert.AreEqual(new TimeOnly(6, 3), restarted.AnalogueTime);
        Assert.IsEmpty(sink.Voltages);
    }

    [TestMethod]
    public async Task ResetOnStartReplacesRememberedTime()
    {
        var first = CreateTarget(new MonitoringPulseSink());
        await first.UpdateAsync(Running("06:03"), testContext.CancellationToken);

        var restarted = CreateTarget(new MonitoringPulseSink(), Settings, new(ResetOnStart: true, new TimeOnly(7, 0)));
        await restarted.UpdateAsync(Running("07:00"), testContext.CancellationToken);

        Assert.AreEqual(new TimeOnly(7, 0), restarted.AnalogueTime);
        Assert.AreEqual("07:00", await File.ReadAllTextAsync(_analogueTimeFile, testContext.CancellationToken));
    }

    [TestMethod]
    public async Task TwentyFourHourClockStepsFromMidnightWithOnePulse()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink, Settings, new(ResetOnStart: true, new TimeOnly(23, 59)));

        await target.UpdateAsync(Running("23:59"), testContext.CancellationToken);
        await target.UpdateAsync(Running("00:00"), testContext.CancellationToken);

        Assert.HasCount(2, sink.Voltages);
        Assert.AreEqual(0, sink.FastForwardCount);
        Assert.AreEqual(new TimeOnly(0, 0), target.AnalogueTime);
    }

    [TestMethod]
    public async Task UnreadableAnalogueTimeFileFallsBackToStartTime()
    {
        await File.WriteAllTextAsync(_analogueTimeFile, "garbage", testContext.CancellationToken);
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink, Settings, new(ResetOnStart: false, new TimeOnly(7, 0)));

        await target.UpdateAsync(Running("07:00"), testContext.CancellationToken);

        Assert.AreEqual(new TimeOnly(7, 0), target.AnalogueTime);
        Assert.IsEmpty(sink.Voltages);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains(_analogueTimeFile, StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task AnalogueTimeFileWithLineEndIsRead()
    {
        await File.WriteAllTextAsync(_analogueTimeFile, "06:30\n", testContext.CancellationToken);
        var target = CreateTarget(new MonitoringPulseSink());

        await target.UpdateAsync(Running("06:30"), testContext.CancellationToken);

        Assert.AreEqual(new TimeOnly(6, 30), target.AnalogueTime);
    }

    [TestMethod]
    public async Task InvalidServerTimeIsIgnoredAndLogged()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await target.UpdateAsync(Running("25:00"), testContext.CancellationToken);

        Assert.IsEmpty(sink.Voltages);
        Assert.AreEqual(SixOClock, target.AnalogueTime);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("25:00", StringComparison.Ordinal), _logger.Entries);
    }

    public void Dispose() => File.Delete(_analogueTimeFile);

    private static ClockStatus Running(string time) => new() { IsRunning = true, Time = time };

    private PulseGenerator CreateTarget(IPulseSink sink, PulseGeneratorSettings? settings = null, CommandLineOptions? startOptions = null) =>
        CreateTarget([sink], settings, startOptions);

    private PulseGenerator CreateTarget(IReadOnlyList<IPulseSink> sinks, PulseGeneratorSettings? settings = null, CommandLineOptions? startOptions = null) =>
        new(settings ?? Settings, sinks, startOptions ?? new(ResetOnStart: false, SixOClock), _analogueTimeFile, new InstantTimeProvider(), _logger);
}
