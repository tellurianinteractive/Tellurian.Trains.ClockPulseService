using Microsoft.Extensions.Logging;
using System.Net;
using System.Threading.Channels;
using Tellurian.Trains.MeetingApp.Contracts;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using Tellurian.Trains.MeetingApp.Contracts.Models;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class ClockEventsReceiverTests
{
    private const string ClockName = "Demo";
    private const string ClientVersion = "2.1.0";
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    private readonly RecordingLogger _logger = new();

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task SendsStatusWhenSnapshotIsCompleteAndForEachChange()
    {
        var client = new TestClockEventsClient(
            new TestConnection([.. Snapshot(ClockState.Running, "06:01"), new ClockHeartbeatEvent(DateTimeOffset.UnixEpoch), Time("06:02")]));

        var (statuses, remaining) = await ReceiveAsync(client, expectedCount: 2);

        Assert.AreEqual("06:01", statuses[0].Time);
        Assert.IsTrue(statuses[0].IsRunning);
        Assert.AreEqual("06:02", statuses[1].Time);
        Assert.IsEmpty(remaining, "Neither partial snapshots nor heartbeats should give a status.");
    }

    [TestMethod]
    public async Task ReconnectsWithNewSnapshotWhenConnectionIsLost()
    {
        var client = new TestClockEventsClient(
            new TestConnection(Snapshot(ClockState.Running, "06:01"), new TimeoutException("Heartbeats missing.")),
            new TestConnection(Snapshot(ClockState.Stopped, "07:00")));

        var (statuses, remaining) = await ReceiveAsync(client, expectedCount: 2);

        Assert.AreEqual("06:01", statuses[0].Time);
        Assert.IsTrue(statuses[0].IsRunning);
        Assert.AreEqual("07:00", statuses[1].Time, "The second connection must start with a new builder, so its first status is its complete snapshot.");
        Assert.IsFalse(statuses[1].IsRunning);
        Assert.IsEmpty(remaining);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains(nameof(TimeoutException), StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task ReconnectsWhenServerEndsStream()
    {
        var client = new TestClockEventsClient(
            new TestConnection(Snapshot(ClockState.Running, "06:01")),
            new TestConnection(Snapshot(ClockState.Running, "06:05")));

        var (statuses, _) = await ReceiveAsync(client, expectedCount: 2);

        Assert.AreEqual("06:05", statuses[1].Time);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("ended", StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task LogsErrorAndKeepsTryingWhenClockDoesNotExist()
    {
        var client = new TestClockEventsClient(
            new TestConnection([], new HttpRequestException("Not found", null, HttpStatusCode.NotFound)),
            new TestConnection(Snapshot(ClockState.Running, "06:01")));

        var (statuses, _) = await ReceiveAsync(client, expectedCount: 1);

        Assert.AreEqual("06:01", statuses[0].Time);
        var error = _logger.Entries.Single(e => e.Level == LogLevel.Error);
        Assert.Contains(ClockName, error.Message);
        Assert.IsInstanceOfType<HttpRequestException>(error.Exception);
    }

    [TestMethod]
    public async Task LogsWarningAndKeepsTryingWhenServerSendsInvalidData()
    {
        var client = new TestClockEventsClient(
            new TestConnection([new ClockConnectedEvent(ClockName, "4.0.1", "127.0.0.1", 10)], new System.Text.Json.JsonException("Invalid event.")),
            new TestConnection(Snapshot(ClockState.Running, "06:01")));

        var (statuses, _) = await ReceiveAsync(client, expectedCount: 1);

        Assert.AreEqual("06:01", statuses[0].Time);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains(nameof(System.Text.Json.JsonException), StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task IdentifiesItselfToServer()
    {
        var client = new TestClockEventsClient(new TestConnection(Snapshot(ClockState.Running, "06:01")));

        await ReceiveAsync(client, expectedCount: 1);

        var request = client.Requests[0];
        Assert.AreEqual(ClockName, request.ClockName);
        Assert.AreEqual(Worker.ServiceName, request.UserName);
        Assert.AreEqual(ClientVersion, request.ClientVersion);
    }

    private async Task<(IReadOnlyList<ClockStatus> Statuses, IReadOnlyList<ClockStatus> Remaining)> ReceiveAsync(TestClockEventsClient client, int expectedCount)
    {
        var receiver = new ClockEventsReceiver(client, ClockName, ClientVersion, TimeSpan.Zero, TimeProvider.System, _logger);
        var channel = Channel.CreateUnbounded<ClockStatus>();
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        var receiving = receiver.ReceiveAsync(channel.Writer, stopping.Token);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        timeout.CancelAfter(TestTimeout);
        List<ClockStatus> statuses = [];
        while (statuses.Count < expectedCount)
        {
            statuses.Add(await channel.Reader.ReadAsync(timeout.Token));
        }

        await stopping.CancelAsync();
        await receiving;
        Assert.IsTrue(channel.Reader.Completion.IsCompleted, "Stopping must complete the channel, so the reader ends.");
        List<ClockStatus> remaining = [];
        await foreach (var status in channel.Reader.ReadAllAsync(timeout.Token))
        {
            remaining.Add(status);
        }
        return (statuses, remaining);
    }

    private static ClockEvent[] Snapshot(ClockState state, string time) =>
    [
        new ClockConnectedEvent(ClockName, "4.0.1", "127.0.0.1", 10),
        new ClockConfigurationEvent(false, 5, GameTime("06:00"), GameTime("18:00"), null!, null!, null, false),
        new ClockStateEvent(state, null, null, null, null, null!),
        new ClockMessageEvent(string.Empty),
        Time(time),
    ];

    private static ClockTimeEvent Time(string time) => new(TimeKind.Game, GameTime(time));

    private static GameTime GameTime(string time) => new(1, Weekday.Monday, time);
}
