using System.Net;
using System.Net.Sockets;
using System.Text;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

// Broadcasts the clock's Server-Sent Events over UDP, one event per datagram in SSE text format:
// "event: <name>\ndata: <json>\n\n", the same names and JSON as the Fastclock server.
// At every heartbeat it also resends the latest snapshot, so clients that start listening later get the full clock state.
internal sealed partial class ServerSentEventsSink(IPEndPoint endpoint, ILogger logger) : IPulseSink, IControlSink, IStatusSink, ITimeSink, IDisposable
{
    private readonly IPEndPoint _endpoint = endpoint;
    private readonly ILogger _logger = logger;
    private readonly UdpClient _client = new() { EnableBroadcast = true };
    private ClockConnectedEvent? _connected;
    private ClockConfigurationEvent? _configuration;
    private ClockStateEvent? _state;
    private ClockMessageEvent? _message;
    private ClockTimeEvent? _time;
    private bool _isSendFailing;

    private IEnumerable<ClockEvent> Snapshot =>
        new ClockEvent?[] { _connected, _configuration, _state, _message, _time }.OfType<ClockEvent>();

    public Task PositiveVoltageAsync() => Task.CompletedTask;
    public Task NegativeVoltageAsync() => Task.CompletedTask;
    public Task ZeroVoltageAsync() => Task.CompletedTask;

    public Task InitializeAsync(TimeOnly analogueStartTime)
    {
        LogStarted(_endpoint);
        return Task.CompletedTask;
    }

    public Task CleanupAsync()
    {
        LogStopped(_endpoint);
        return Task.CompletedTask;
    }

    public Task ConnectedAsync(ClockConnectedEvent connected) => ForwardAsync(connected);
    public Task ConfigurationChangedAsync(ClockConfigurationEvent configuration) => ForwardAsync(configuration);
    public Task StateChangedAsync(ClockStateEvent state) => ForwardAsync(state);
    public Task MessageChangedAsync(ClockMessageEvent message) => ForwardAsync(message);
    public Task TimeChangedAsync(ClockTimeEvent time) => ForwardAsync(time);

    public async Task HeartbeatAsync(ClockHeartbeatEvent heartbeat)
    {
        await SendAsync(heartbeat);
        foreach (var snapshotEvent in Snapshot)
        {
            await SendAsync(snapshotEvent);
        }
    }

    public void Dispose() => _client.Dispose();

    public static string AsServerSentEvent(ClockEvent clockEvent) =>
        $"event: {ClockEventNames.Of(clockEvent)}\ndata: {ClockEventJson.Serialize(clockEvent)}\n\n";

    private async Task ForwardAsync(ClockEvent clockEvent)
    {
        Remember(clockEvent);
        await SendAsync(clockEvent);
    }

    // Unchanged events are not repeated after a reconnect, so the stored ones stay valid across connections.
    private void Remember(ClockEvent clockEvent)
    {
        switch (clockEvent)
        {
            case ClockConnectedEvent connected:
                _connected = connected;
                break;
            case ClockConfigurationEvent configuration:
                _configuration = configuration;
                break;
            case ClockStateEvent state:
                _state = state;
                break;
            case ClockMessageEvent message:
                _message = message;
                break;
            case ClockTimeEvent time:
                _time = time;
                break;
        }
    }

    // Logs only the first failure and the recovery: a network outage would otherwise log every event.
    private async Task SendAsync(ClockEvent clockEvent)
    {
        try
        {
            await _client.SendAsync(Encoding.UTF8.GetBytes(AsServerSentEvent(clockEvent)), _endpoint);
            if (!_isSendFailing) return;
            _isSendFailing = false;
            LogSendRecovered(_endpoint);
        }
        catch (SocketException ex)
        {
            if (_isSendFailing) return;
            _isSendFailing = true;
            LogSendFailed(_endpoint, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Server-Sent Events broadcast started on {Endpoint}.")]
    private partial void LogStarted(IPEndPoint endpoint);

    [LoggerMessage(Level = LogLevel.Information, Message = "Server-Sent Events broadcast stopped on {Endpoint}.")]
    private partial void LogStopped(IPEndPoint endpoint);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Server-Sent Events broadcast on {Endpoint} failed; further failures are not logged until it works again.")]
    private partial void LogSendFailed(IPEndPoint endpoint, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Server-Sent Events broadcast on {Endpoint} works again.")]
    private partial void LogSendRecovered(IPEndPoint endpoint);
}
