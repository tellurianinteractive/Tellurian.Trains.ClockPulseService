using System.Net;
using System.Net.Sockets;
using System.Text;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class UdpBroadcastSinkTests(TestContext testContext)
{
    [TestMethod]
    public async Task SendsOneCharacterPerSignal()
    {
        using var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        using var target = new UdpBroadcastSink((IPEndPoint)receiver.Client.LocalEndPoint!, new RecordingLogger());

        await target.PositiveVoltageAsync();
        await target.ZeroVoltageAsync();
        await target.NegativeVoltageAsync();
        await target.ClockIsStartedAsync();
        await target.ClockIsStoppedAsync();
        await target.SessionIsCompletedAsync();

        var received = new StringBuilder();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(testContext.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        for (var i = 0; i < 6; i++)
        {
            received.Append(Encoding.ASCII.GetString((await receiver.ReceiveAsync(timeout.Token)).Buffer));
        }
        Assert.AreEqual("+_-|-X", received.ToString());
    }
}
