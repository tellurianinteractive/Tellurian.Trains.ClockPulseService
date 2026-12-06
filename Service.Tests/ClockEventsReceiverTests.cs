using Microsoft.Extensions.Logging;
using System.Net;
using System.Threading.Channels;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using static Tellurian.Trains.ClockPulseApp.Service.Tests.TestEvents;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class ClockEventsReceiverTests(TestContext testContext)
{
    private const string ClientVersion = "4.0.0";
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    private readonly RecordingLogger _logger = new();

    [TestMethod]
    public async Task PassesOnEveryEventInOrder()
    {
        ClockEvent[] events = [.. Snapshot(ClockState.Running, "06:01"), Heartbeat(), Time("06:02")];
        var client = new TestClockEventsClient(new TestConnection(events));

        var (received, remaining) = await ReceiveAsync(client, events.Length);

        Assert.AreSequenceEqual(events, received.ToArray());
        Assert.IsEmpty(remaining);
    }

    [TestMethod]
    public async Task ReconnectsWhenConnectionIsLost()
    {
        var client = new TestClockEventsClient(
            new TestConnection(Snapshot(ClockState.Running, "06:01"), new TimeoutException("Heartbeats missing.")),
            new TestConnection(Snapshot(ClockState.Stopped, "07:00")));

        var (received, _) = await ReceiveAsync(client, 10);

        Assert.AreEqual(Time("07:00"), received[^1]);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains(nameof(TimeoutException), StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task UnavailableClockIsLoggedButNotPassedOn()
    {
        var client = new TestClockEventsClient(
            new TestConnection([Connected()], new TimeoutException("Heartbeats missing.")),
            new TestConnection([Connected("4.0.2")]));

        var (received, remaining) = await ReceiveAsync(client, 2);

        Assert.AreSequenceEqual(new ClockEvent[] { Connected(), Connected("4.0.2") }, received.ToArray());
        Assert.IsEmpty(remaining);
        Assert.Contains(e => e.Message.Contains("Connecting again in", StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task ReconnectsWhenServerEndsStream()
    {
        var client = new TestClockEventsClient(
            new TestConnection(Snapshot(ClockState.Running, "06:01")),
            new TestConnection(Snapshot(ClockState.Running, "06:05")));

        var (received, _) = await ReceiveAsync(client, 10);

        Assert.AreEqual(Time("06:05"), received[^1]);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("ended", StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task LogsErrorAndKeepsTryingWhenClockDoesNotExist()
    {
        var client = new TestClockEventsClient(
            new TestConnection([], new HttpRequestException("Not found", null, HttpStatusCode.NotFound)),
            new TestConnection([Connected()]));

        var (received, _) = await ReceiveAsync(client, 1);

        Assert.AreEqual(Connected(), received[0]);
        var error = _logger.Entries.Single(e => e.Level == LogLevel.Error);
        Assert.Contains(ClockName, error.Message);
        Assert.IsInstanceOfType<HttpRequestException>(error.Exception);
    }

    [TestMethod]
    public async Task LogsWarningAndKeepsTryingWhenServerSendsInvalidData()
    {
        var client = new TestClockEventsClient(
            new TestConnection([Connected()], new System.Text.Json.JsonException("Invalid event.")),
            new TestConnection([Connected("4.0.2")]));

        var (received, _) = await ReceiveAsync(client, 2);

        Assert.AreEqual(Connected("4.0.2"), received[1]);
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains(nameof(System.Text.Json.JsonException), StringComparison.Ordinal), _logger.Entries);
    }

    [TestMethod]
    public async Task IdentifiesItselfToServer()
    {
        var client = new TestClockEventsClient(new TestConnection([Connected()]));

        await ReceiveAsync(client, 1);

        var request = client.Requests[0];
        Assert.AreEqual(ClockName, request.ClockName);
        Assert.AreEqual(Worker.ServiceName, request.UserName);
        Assert.AreEqual(ClientVersion, request.ClientVersion);
    }

    private async Task<(IReadOnlyList<ClockEvent> Received, IReadOnlyList<ClockEvent> Remaining)> ReceiveAsync(TestClockEventsClient client, int expectedCount)
    {
        var receiver = new ClockEventsReceiver(client, ClockName, ClientVersion, new InstantTimeProvider(), _logger);
        var channel = Channel.CreateUnbounded<ClockEvent>();
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(testContext.CancellationToken);
        var receiving = receiver.ReceiveAsync(channel.Writer, stopping.Token);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(testContext.CancellationToken);
        timeout.CancelAfter(TestTimeout);
        List<ClockEvent> received = [];
        while (received.Count < expectedCount)
        {
            received.Add(await channel.Reader.ReadAsync(timeout.Token));
        }

        await stopping.CancelAsync();
        await receiving;
        Assert.IsTrue(channel.Reader.Completion.IsCompleted, "Stopping must complete the channel, so the reader ends.");
        List<ClockEvent> remaining = [];
        await foreach (var clockEvent in channel.Reader.ReadAllAsync(timeout.Token))
        {
            remaining.Add(clockEvent);
        }
        return (received, remaining);
    }
}
