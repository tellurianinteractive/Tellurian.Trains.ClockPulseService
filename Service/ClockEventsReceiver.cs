using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Threading.Channels;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

// Reads the clock's event stream and writes every event to the channel, in the order the server sent them.
// When the connection is lost it waits reconnectDelay and connects again; each connection starts with a full snapshot.
internal sealed partial class ClockEventsReceiver(IClockEventsClient client, string clockName, string? clientVersion, TimeSpan reconnectDelay, TimeProvider timeProvider, ILogger logger)
{
    public const string UserName = Worker.ServiceName;

    private readonly IClockEventsClient _client = client;
    private readonly string _clockName = clockName;
    private readonly string? _clientVersion = clientVersion;
    private readonly TimeSpan _reconnectDelay = reconnectDelay;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger _logger = logger;

    public async Task ReceiveAsync(ChannelWriter<ClockEvent> events, CancellationToken cancellationToken = default)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await ReceiveFromOneConnectionAsync(events, cancellationToken);
                LogReconnecting(_clockName, _reconnectDelay.TotalSeconds);
                await Task.Delay(_reconnectDelay, _timeProvider, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            events.TryComplete();
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Any failure of a connection is logged and followed by a reconnect; the service must keep running.")]
    private async Task ReceiveFromOneConnectionAsync(ChannelWriter<ClockEvent> events, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var clockEvent in _client.ReadAsync(_clockName, UserName, _clientVersion, cancellationToken))
            {
                if (clockEvent is ClockConnectedEvent connected) LogConnected(_clockName, connected.ServerVersion);
                if (clockEvent is ClockTimeEvent time) LogTimeReceived(_clockName, time.Kind, time.Time.Time);
                events.TryWrite(clockEvent);
            }
            LogStreamEnded(_clockName);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            LogClockNotFound(_clockName, ex);
        }
        catch (Exception ex)
        {
            LogConnectionLost(_clockName, ex.GetType().Name, ex.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to clock {ClockName} on server version {ServerVersion}.")]
    private partial void LogConnected(string clockName, string serverVersion);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Clock {ClockName} {Kind} time received: {Time}.")]
    private partial void LogTimeReceived(string clockName, TimeKind kind, string time);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Clock {ClockName} event stream was ended by the server.")]
    private partial void LogStreamEnded(string clockName);

    [LoggerMessage(Level = LogLevel.Error, Message = "Clock {ClockName} was not found. Check ClockName, and that the clock server is a version with Server-Sent Events.")]
    private partial void LogClockNotFound(string clockName, Exception exception);

    // Without the exception object: a stack trace at every reconnect would flood the log during a server outage.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Clock {ClockName} connection lost ({ErrorType}): {Reason}")]
    private partial void LogConnectionLost(string clockName, string errorType, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Clock {ClockName} reconnecting in {Seconds} s.")]
    private partial void LogReconnecting(string clockName, double seconds);
}
