using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Tellurian.Trains.ClockPulseApp.Service.Settings;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

// End-to-end over loopback UDP. Each test binds its own ephemeral ports, so tests can run in parallel.
[TestClass]
internal sealed class ZNServerSinkTests(TestContext testContext) : IDisposable
{
    private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan SilenceTimeout = TimeSpan.FromMilliseconds(500);

    private readonly UdpClient _discoverySocket = new(new IPEndPoint(IPAddress.Loopback, 0));
    private readonly UdpClient _serverSocket = new(new IPEndPoint(IPAddress.Loopback, 0));
    private readonly RecordingLogger _logger = new();

    private ZNServerSinkSettings Settings => new()
    {
        Disabled = false,
        DiscoveryIPAddress = IPAddress.Loopback.ToString(),
        DiscoveryPort = Port(_discoverySocket),
        DiscoverySeconds = 1,
        StationCode = "TST",
        StationName = "Test Station",
    };

    [TestMethod]
    public async Task DiscoversServerAndIdentifiesStation()
    {
        await using var target = CreateTarget(Settings);

        var initializing = target.InitializeAsync(new TimeOnly(6, 0));
        var request = await ReceiveAsync(_discoverySocket);
        Assert.AreEqual("ZNSERVER?", Text(request));
        await AnswerDiscoveryAsync(request, $"ZNSERVERPORT:{Port(_serverSocket)}");

        Assert.AreEqual("ID:TST,Test Station\r\n", Text(await ReceiveAsync(_serverSocket)));
        await initializing;
    }

    [TestMethod]
    public async Task SendsTimeInTwentyFourHourFormat()
    {
        await using var target = await CreateConnectedTargetAsync();

        await target.TimeChangedAsync(TestEvents.Time("18:05"));

        Assert.AreEqual("UHR:18:05", Text(await ReceiveAsync(_serverSocket)));
    }

    [TestMethod]
    public async Task IgnoresRealTime()
    {
        await using var target = await CreateConnectedTargetAsync();

        await target.TimeChangedAsync(TestEvents.RealTime("10:15"));

        Assert.IsNull(await TryReceiveAsync(_serverSocket, SilenceTimeout));
    }

    [TestMethod]
    public async Task IgnoresPulses()
    {
        await using var target = await CreateConnectedTargetAsync();

        await target.PositiveVoltageAsync();
        await target.ZeroVoltageAsync();
        await target.NegativeVoltageAsync();

        Assert.IsNull(await TryReceiveAsync(_serverSocket, SilenceTimeout));
    }

    [TestMethod]
    public async Task RetriesDiscoveryAfterInvalidPort()
    {
        await using var target = CreateTarget(Settings);

        var initializing = target.InitializeAsync(new TimeOnly(6, 0));
        await AnswerDiscoveryAsync(await ReceiveAsync(_discoverySocket), "ZNSERVERPORT:invalid");

        Assert.AreEqual("ZNSERVER?", Text(await ReceiveAsync(_discoverySocket)));
        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("invalid", StringComparison.Ordinal), _logger.Entries);
        await initializing;
    }

    [TestMethod]
    public async Task LogsWarningWhenNoServerAnswers()
    {
        var settings = Settings;
        _discoverySocket.Dispose();
        await using var target = CreateTarget(settings);

        await target.InitializeAsync(new TimeOnly(6, 0));

        Assert.Contains(e => e.Level == LogLevel.Warning && e.Message.Contains("No ZNServer response", StringComparison.Ordinal), _logger.Entries);
        Assert.DoesNotContain(e => e.Level == LogLevel.Error, _logger.Entries);
    }

    [TestMethod]
    public async Task DisabledSinkDoesNotDiscover()
    {
        await using var target = CreateTarget(Settings with { Disabled = true });

        await target.InitializeAsync(new TimeOnly(6, 0));

        Assert.IsNull(await TryReceiveAsync(_discoverySocket, SilenceTimeout));
    }

    [TestMethod]
    public async Task FindsServerThatStartsLater()
    {
        var time = new FakeTimeProvider();
        await using var target = new ZNServerSink(Settings, time, _logger);

        var initializing = target.InitializeAsync(new TimeOnly(6, 0));
        await ReceiveAsync(_discoverySocket);
        while (!initializing.IsCompleted)
        {
            time.Advance(TimeSpan.FromMilliseconds(100));
            await Task.Yield();
        }
        await initializing;
        Assert.Contains(e => e.Message.Contains("No ZNServer response", StringComparison.Ordinal), _logger.Entries);

        time.Advance(TimeSpan.FromMinutes(1));
        await AnswerDiscoveryAsync(await ReceiveAsync(_discoverySocket), $"ZNSERVERPORT:{Port(_serverSocket)}");

        Assert.AreEqual("ID:TST,Test Station\r\n", Text(await ReceiveAsync(_serverSocket)));
    }

    [TestMethod]
    public async Task TimeChangeDoesNotWaitForDiscoveryAndLatestTimeIsSentWhenServerIsFound()
    {
        var time = new FakeTimeProvider();
        await using var target = new ZNServerSink(Settings, time, _logger);

        var initializing = target.InitializeAsync(new TimeOnly(6, 0));
        var request = await ReceiveAsync(_discoverySocket);
        var timeChange = target.TimeChangedAsync(TestEvents.Time("18:05"));

        Assert.IsTrue(timeChange.IsCompleted, "A time change must not wait for a discovery in progress.");
        await timeChange;
        await AnswerDiscoveryAsync(request, $"ZNSERVERPORT:{Port(_serverSocket)}");
        Assert.AreEqual("ID:TST,Test Station\r\n", Text(await ReceiveAsync(_serverSocket)));
        Assert.AreEqual("UHR:18:05", Text(await ReceiveAsync(_serverSocket)));
        await initializing;
    }

    public void Dispose()
    {
        _discoverySocket.Dispose();
        _serverSocket.Dispose();
    }

    private static int Port(UdpClient socket) => ((IPEndPoint)socket.Client.LocalEndPoint!).Port;

    private static string Text(UdpReceiveResult result) => Encoding.UTF8.GetString(result.Buffer);

    private ZNServerSink CreateTarget(ZNServerSinkSettings settings) => new(settings, TimeProvider.System, _logger);

    private async Task<ZNServerSink> CreateConnectedTargetAsync()
    {
        var target = CreateTarget(Settings);
        var initializing = target.InitializeAsync(new TimeOnly(6, 0));
        await AnswerDiscoveryAsync(await ReceiveAsync(_discoverySocket), $"ZNSERVERPORT:{Port(_serverSocket)}");
        await ReceiveAsync(_serverSocket);
        await initializing;
        return target;
    }

    private async Task AnswerDiscoveryAsync(UdpReceiveResult request, string answer) =>
        await _discoverySocket.SendAsync(Encoding.UTF8.GetBytes(answer), request.RemoteEndPoint, testContext.CancellationToken);

    private async Task<UdpReceiveResult> ReceiveAsync(UdpClient socket) =>
        await TryReceiveAsync(socket, ReceiveTimeout) ?? throw new AssertFailedException("No UDP message received in time.");

    private async Task<UdpReceiveResult?> TryReceiveAsync(UdpClient socket, TimeSpan timeout)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(testContext.CancellationToken);
        cancellation.CancelAfter(timeout);
        try
        {
            return await socket.ReceiveAsync(cancellation.Token);
        }
        catch (OperationCanceledException) when (!testContext.CancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }
}
