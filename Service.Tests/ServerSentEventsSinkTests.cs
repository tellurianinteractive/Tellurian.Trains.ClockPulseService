using System.Net;
using System.Net.Sockets;
using System.Text;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using static Tellurian.Trains.ClockPulseApp.Service.Tests.TestEvents;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

// End-to-end over loopback UDP on an ephemeral port, so tests can run in parallel.
[TestClass]
internal sealed class ServerSentEventsSinkTests(TestContext testContext) : IDisposable
{
    private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SilenceTimeout = TimeSpan.FromMilliseconds(500);

    private readonly UdpClient _receiver = new(new IPEndPoint(IPAddress.Loopback, 0));
    private ServerSentEventsSink? _target;

    private ServerSentEventsSink Target => _target ??= new ServerSentEventsSink((IPEndPoint)_receiver.Client.LocalEndPoint!, new RecordingLogger());

    [TestMethod]
    public async Task SendsEachEventInServerSentEventsFormat()
    {
        var time = Time("06:01");

        await Target.TimeChangedAsync(time);

        var datagram = await ReceiveAsync();
        Assert.AreEqual($"event: time\ndata: {ClockEventJson.Serialize(time)}\n\n", datagram);
        Assert.AreEqual(time, Parse(datagram));
    }

    [TestMethod]
    public async Task SendsEveryKindOfEvent()
    {
        await SendSnapshotAsync("06:01");
        await ((IControlSink)Target).HeartbeatAsync(Heartbeat());

        var received = await ReceiveEventsAsync(6);

        Assert.AreSequenceEqual(new ClockEvent[] { Connected(), Configuration(), State(ClockState.Running), Message(), Time("06:01"), Heartbeat() }, received);
    }

    [TestMethod]
    public async Task HeartbeatResendsLatestSnapshot()
    {
        await SendSnapshotAsync("06:01");
        await Target.TimeChangedAsync(Time("06:02"));
        await ReceiveEventsAsync(6);

        await ((IControlSink)Target).HeartbeatAsync(Heartbeat());

        Assert.AreSequenceEqual(
            new ClockEvent[] { Heartbeat(), Connected(), Configuration(), State(ClockState.Running), Message(), Time("06:02") },
            await ReceiveEventsAsync(6));
    }

    [TestMethod]
    public async Task SnapshotKeepsUnchangedEventsAfterReconnect()
    {
        await SendSnapshotAsync("06:01");
        await ReceiveEventsAsync(5);

        await ((IControlSink)Target).ConnectedAsync(Connected("4.0.2"));
        await ((IControlSink)Target).HeartbeatAsync(Heartbeat());

        Assert.AreSequenceEqual(
            new ClockEvent[] { Connected("4.0.2"), Heartbeat(), Connected("4.0.2"), Configuration(), State(ClockState.Running), Message(), Time("06:01") },
            await ReceiveEventsAsync(7));
    }

    [TestMethod]
    public async Task SendFailureIsLoggedOnceUntilSendingWorksAgain()
    {
        var logger = new RecordingLogger();
        using var target = new ServerSentEventsSink(new IPEndPoint(IPAddress.IPv6Loopback, 9), logger);

        await target.TimeChangedAsync(Time("06:01"));
        await target.TimeChangedAsync(Time("06:02"));
        await ((IControlSink)target).HeartbeatAsync(Heartbeat());

        Assert.ContainsSingle(logger.Entries.Where(e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Exception is SocketException));
    }

    [TestMethod]
    public async Task IgnoresPulses()
    {
        await Target.PositiveVoltageAsync();
        await Target.ZeroVoltageAsync();
        await Target.NegativeVoltageAsync();

        Assert.IsNull(await TryReceiveAsync(SilenceTimeout));
    }

    public void Dispose()
    {
        _target?.Dispose();
        _receiver.Dispose();
    }

    private async Task SendSnapshotAsync(string time)
    {
        await ((IControlSink)Target).ConnectedAsync(Connected());
        await Target.ConfigurationChangedAsync(Configuration());
        await Target.StateChangedAsync(State(ClockState.Running));
        await Target.MessageChangedAsync(Message());
        await Target.TimeChangedAsync(Time(time));
    }

    private static ClockEvent? Parse(string datagram)
    {
        var lines = datagram.Split('\n');
        return ClockEventJson.Deserialize(lines[0]["event: ".Length..], lines[1]["data: ".Length..]);
    }

    private async Task<IReadOnlyList<ClockEvent?>> ReceiveEventsAsync(int count)
    {
        List<ClockEvent?> events = [];
        for (var i = 0; i < count; i++) events.Add(Parse(await ReceiveAsync()));
        return events;
    }

    private async Task<string> ReceiveAsync() =>
        await TryReceiveAsync(ReceiveTimeout) ?? throw new AssertFailedException("No UDP message received in time.");

    private async Task<string?> TryReceiveAsync(TimeSpan timeout)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testContext.CancellationToken);
        cancellation.CancelAfter(timeout);
        try
        {
            return Encoding.UTF8.GetString((await _receiver.ReceiveAsync(cancellation.Token)).Buffer);
        }
        catch (OperationCanceledException) when (!testContext.CancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
