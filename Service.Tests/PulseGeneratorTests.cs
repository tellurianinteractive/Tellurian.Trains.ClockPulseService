using Microsoft.Extensions.Logging;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;
using Tellurian.Trains.ClockPulseApp.Service.Settings;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using static Tellurian.Trains.ClockPulseApp.Service.Tests.TestEvents;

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
    };

    private readonly string _analogueTimeFile = Path.Combine(Path.GetTempPath(), $"AnalogueTime-{Guid.NewGuid():N}.txt");
    private readonly RecordingLogger _logger = new();

    [TestMethod]
    public async Task GameTimeMovesAnalogueClocksWithAlternatingPolarity()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await RunAsync(target, Time("06:01"), Time("06:02"), Time("06:03"));

        Assert.AreSequenceEqual(new[] { -12, 0, 12, 0, -12, 0 }, sink.Voltages.ToArray());
        Assert.AreEqual(new TimeOnly(6, 3), target.AnalogueTime);
    }

    [TestMethod]
    public async Task FlipPolarityReversesPulses()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink, Settings with { FlipPolarity = true });

        await RunAsync(target, Time("06:01"), Time("06:02"));

        Assert.AreSequenceEqual(new[] { 12, 0, -12, 0 }, sink.Voltages.ToArray());
    }

    [TestMethod]
    public async Task RealTimeNeverMovesAnalogueClocks()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await RunAsync(target, State(ClockState.Paused), RealTime("10:00"));

        Assert.IsEmpty(sink.Voltages);
        Assert.AreEqual(SixOClock, target.AnalogueTime);
        Assert.Contains(RealTime("10:00"), sink.Events);
    }

    [TestMethod]
    public async Task GameTimeFastForwardsAnalogueClocksAlsoWhenClockIsStopped()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await RunAsync(target, State(ClockState.Stopped), Time("06:10"));

        Assert.AreEqual(new TimeOnly(6, 10), target.AnalogueTime);
        Assert.HasCount(20, sink.Voltages);
        Assert.AreEqual(1, sink.FastForwardCount);
    }

    [TestMethod]
    public async Task TwelveHourClockStepsFrom1259To1WithOnePulse()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink, Settings with { Use12HourClock = true }, new(ResetOnStart: true, new TimeOnly(12, 59)));

        await RunAsync(target, Time("13:00"));

        Assert.HasCount(2, sink.Voltages);
        Assert.AreEqual(0, sink.FastForwardCount);
        Assert.AreEqual(new TimeOnly(1, 0), target.AnalogueTime);
    }

    [TestMethod]
    public async Task TwentyFourHourClockStepsFromMidnightWithOnePulse()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink, Settings, new(ResetOnStart: true, new TimeOnly(23, 59)));

        await RunAsync(target, Time("00:00"));

        Assert.HasCount(2, sink.Voltages);
        Assert.AreEqual(0, sink.FastForwardCount);
        Assert.AreEqual(new TimeOnly(0, 0), target.AnalogueTime);
    }

    [TestMethod]
    public async Task EachChangeReachesSinksOnceAlsoAfterReconnect()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await RunAsync(target, [.. Snapshot(ClockState.Running, "06:00"), Heartbeat(), .. Snapshot(ClockState.Running, "06:00"), State(ClockState.Paused)]);

        Assert.AreSequenceEqual(
            new ClockEvent[] { Connected(), Configuration(), State(ClockState.Running), Message(), Time("06:00"), Heartbeat(), Connected(), State(ClockState.Paused) },
            sink.Events.ToArray());
    }

    [TestMethod]
    public async Task FailingSinkDoesNotStopOtherSinksAndIsLogged()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget([new FailingPulseSink(), sink]);

        await RunAsync(target, [.. Snapshot(ClockState.Running, "06:00"), Time("06:03")]);

        Assert.AreEqual(new TimeOnly(6, 3), target.AnalogueTime);
        Assert.HasCount(6, sink.Voltages);
        Assert.HasCount(6, sink.Events);
        var failures = _logger.Entries.Count(e => e.Level == LogLevel.Error && e.Exception is InvalidOperationException);
        Assert.IsGreaterThanOrEqualTo(10, failures, "Initialization, every event, fast-forward and pulses should each log the failing sink.");
    }

    [TestMethod]
    public async Task RepeatedSinkFailureIsLoggedOnceUntilItWorksAgain()
    {
        var sink = new SwitchableFailingSink();
        var target = CreateTarget(sink);
        await target.InitializeAsync(testContext.CancellationToken);

        await target.HandleAsync(Heartbeat());
        await target.HandleAsync(Heartbeat());
        await target.HandleAsync(Heartbeat());
        sink.IsFailing = false;
        await target.HandleAsync(Heartbeat());
        sink.IsFailing = true;
        await target.HandleAsync(Heartbeat());

        Assert.HasCount(2, _logger.Entries.Where(e => e.Level == LogLevel.Error));
        Assert.ContainsSingle(_logger.Entries.Where(e => e.Level == LogLevel.Information && e.Message.Contains("works again", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task InvalidGameTimeIsIgnoredAndLogged()
    {
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink);

        await RunAsync(target, Time("25:00"));

        Assert.IsEmpty(sink.Voltages);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("25:00", StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task AnalogueTimeIsRememberedAfterRestart()
    {
        await RunAsync(CreateTarget(new MonitoringPulseSink()), Time("06:03"));

        var sink = new MonitoringPulseSink();
        var restarted = CreateTarget(sink);
        await RunAsync(restarted, Time("06:03"));

        Assert.AreEqual(new TimeOnly(6, 3), restarted.AnalogueTime);
        Assert.IsEmpty(sink.Voltages);
    }

    [TestMethod]
    public async Task ResetOnStartReplacesRememberedTime()
    {
        await RunAsync(CreateTarget(new MonitoringPulseSink()), Time("06:03"));

        var restarted = CreateTarget(new MonitoringPulseSink(), Settings, new(ResetOnStart: true, new TimeOnly(7, 0)));
        await RunAsync(restarted, Time("07:00"));

        Assert.AreEqual(new TimeOnly(7, 0), restarted.AnalogueTime);
        Assert.AreEqual("07:00", await File.ReadAllTextAsync(_analogueTimeFile, testContext.CancellationToken));
    }

    [TestMethod]
    public async Task UnreadableAnalogueTimeFileFallsBackToStartTime()
    {
        await File.WriteAllTextAsync(_analogueTimeFile, "garbage", testContext.CancellationToken);
        var sink = new MonitoringPulseSink();
        var target = CreateTarget(sink, Settings, new(ResetOnStart: false, new TimeOnly(7, 0)));

        await RunAsync(target, Time("07:00"));

        Assert.AreEqual(new TimeOnly(7, 0), target.AnalogueTime);
        Assert.IsEmpty(sink.Voltages);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains(_analogueTimeFile, StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task AnalogueTimeFileWithLineEndIsRead()
    {
        await File.WriteAllTextAsync(_analogueTimeFile, "06:30\n", testContext.CancellationToken);
        var target = CreateTarget(new MonitoringPulseSink());

        await RunAsync(target, Time("06:30"));

        Assert.AreEqual(new TimeOnly(6, 30), target.AnalogueTime);
    }

    [TestMethod]
    public async Task AnalogueTimeIsSavedWithoutLeavingATemporaryFile()
    {
        await RunAsync(CreateTarget(new MonitoringPulseSink()), Time("06:03"));

        Assert.AreEqual("06:03", await File.ReadAllTextAsync(_analogueTimeFile, testContext.CancellationToken));
        Assert.IsFalse(File.Exists(TemporaryAnalogueTimeFile));
    }

    [TestMethod]
    public async Task LeftOverTemporaryFileDoesNotStopSaving()
    {
        await File.WriteAllTextAsync(TemporaryAnalogueTimeFile, "", testContext.CancellationToken);

        await RunAsync(CreateTarget(new MonitoringPulseSink()), Time("06:01"));

        Assert.AreEqual("06:01", await File.ReadAllTextAsync(_analogueTimeFile, testContext.CancellationToken));
        Assert.IsFalse(File.Exists(TemporaryAnalogueTimeFile));
    }

    public void Dispose()
    {
        File.Delete(_analogueTimeFile);
        File.Delete(TemporaryAnalogueTimeFile);
    }

    private string TemporaryAnalogueTimeFile => $"{_analogueTimeFile}.tmp";

    private async Task RunAsync(PulseGenerator target, params ClockEvent[] events)
    {
        await target.InitializeAsync(testContext.CancellationToken);
        var analogueClocks = target.RunAnalogueClocksAsync(testContext.CancellationToken);
        foreach (var clockEvent in events) await target.HandleAsync(clockEvent);
        target.CompleteAnalogueClocks();
        await analogueClocks;
    }

    private PulseGenerator CreateTarget(IPulseSink sink, PulseGeneratorSettings? settings = null, CommandLineOptions? startOptions = null) =>
        CreateTarget([sink], settings, startOptions);

    private PulseGenerator CreateTarget(IReadOnlyList<IPulseSink> sinks, PulseGeneratorSettings? settings = null, CommandLineOptions? startOptions = null) =>
        new(settings ?? Settings, sinks, startOptions ?? new(ResetOnStart: false, SixOClock), _analogueTimeFile, new InstantTimeProvider(), _logger);
}
