using System.Net;
using System.Threading.Channels;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

// Follows the clock's event stream with ClockEventsFollower, which connects again whenever the connection is lost,
// and writes every event to the channel in the order the server sent them. Each connection starts with a full snapshot.
internal sealed partial class ClockEventsReceiver(IClockEventsClient client, string clockName, string? clientVersion, TimeProvider timeProvider, ILogger logger)
{
    public const string UserName = Worker.ServiceName;

    private readonly ClockEventsFollower _follower = new(client, timeProvider);
    private readonly string _clockName = clockName;
    private readonly string? _clientVersion = clientVersion;
    private readonly ILogger _logger = logger;

    public async Task ReceiveAsync(ChannelWriter<ClockEvent> events, CancellationToken cancellationToken = default)
    {
        try
        {
            await foreach (var following in _follower.FollowAsync(_clockName, UserName, _clientVersion, cancellationToken))
            {
                switch (following)
                {
                    case ClockEvent clockEvent:
                        LogReceived(clockEvent);
                        events.TryWrite(clockEvent);
                        break;
                    case ClockUnavailable unavailable:
                        LogUnavailable(unavailable);
                        break;
                    case null:
                        break;
                }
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

    private void LogReceived(ClockEvent clockEvent)
    {
        if (clockEvent is ClockConnectedEvent connected) LogConnected(_clockName, connected.ServerVersion);
        else if (clockEvent is ClockTimeEvent time) LogTimeReceived(_clockName, time.Kind, time.Time.Time);
    }

    private void LogUnavailable(ClockUnavailable unavailable)
    {
        var retryInSeconds = unavailable.RetryIn.TotalSeconds;
        if (unavailable.Reason is null) LogStreamEnded(_clockName, retryInSeconds);
        else if (unavailable.Reason is HttpRequestException { StatusCode: HttpStatusCode.NotFound } notFound) LogClockNotFound(_clockName, retryInSeconds, notFound);
        else LogConnectionLost(_clockName, unavailable.Reason.GetType().Name, unavailable.Reason.Message, retryInSeconds);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Connected to clock {ClockName} on server version {ServerVersion}.")]
    private partial void LogConnected(string clockName, string serverVersion);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Clock {ClockName} {Kind} time received: {Time}.")]
    private partial void LogTimeReceived(string clockName, TimeKind kind, string time);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Clock {ClockName} event stream was ended by the server; connecting again in {Seconds} s.")]
    private partial void LogStreamEnded(string clockName, double seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "Clock {ClockName} was not found; trying again in {Seconds} s. Check ClockName, and that the clock server is Fastclock 4.0 or later.")]
    private partial void LogClockNotFound(string clockName, double seconds, Exception exception);

    // Without the exception object: a stack trace at every reconnect would flood the log during a server outage.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Clock {ClockName} connection lost ({ErrorType}): {Reason} Connecting again in {Seconds} s.")]
    private partial void LogConnectionLost(string clockName, string errorType, string reason, double seconds);
}
