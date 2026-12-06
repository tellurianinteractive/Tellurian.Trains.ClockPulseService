using System.Net;
using System.Net.Sockets;
using System.Text;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using static Tellurian.Trains.ClockPulseApp.Service.Tests.TestEvents;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class UdpBroadcastSinkTests(TestContext testContext) : IDisposable
{
    private readonly UdpClient _receiver = new(new IPEndPoint(IPAddress.Loopback, 0));

    [TestMethod]
    public async Task SendsOneCharacterPerPulse()
    {
        using var target = CreateTarget();

        await target.PositiveVoltageAsync();
        await target.ZeroVoltageAsync();
        await target.NegativeVoltageAsync();

        Assert.AreEqual("+_-", await ReceiveAsync(3));
    }

    [TestMethod]
    public async Task SendsStartedStoppedAndCompleted()
    {
        using var target = CreateTarget();

        await target.StateChangedAsync(State(ClockState.Running));
        await target.StateChangedAsync(State(ClockState.Break));
        await target.StateChangedAsync(State(ClockState.Paused));
        await target.StateChangedAsync(State(ClockState.Completed));

        Assert.AreEqual("|--X", await ReceiveAsync(4));
    }

    public void Dispose() => _receiver.Dispose();

    private UdpBroadcastSink CreateTarget() =>
        new((IPEndPoint)_receiver.Client.LocalEndPoint!, TimeSpan.FromSeconds(5), new InstantTimeProvider(), new RecordingLogger());

    private async Task<string> ReceiveAsync(int count)
    {
        var received = new StringBuilder();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(testContext.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        for (var i = 0; i < count; i++)
        {
            received.Append(Encoding.ASCII.GetString((await _receiver.ReceiveAsync(timeout.Token)).Buffer));
        }
        return received.ToString();
    }
}
