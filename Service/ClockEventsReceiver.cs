using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Threading.Channels;
using Tellurian.Trains.MeetingApp.Contracts;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

internal sealed partial class ClockEventsReceiver(IClockEventsClient client, string clockName, string? clientVersion, TimeSpan reconnectDelay, TimeProvider timeProvider, ILogger logger)
{
    public const string UserName = Worker.ServiceName;

    private readonly IClockEventsClient _client = client;
    private readonly string _clockName = clockName;
    private readonly string? _clientVersion = clientVersion;
    private readonly TimeSpan _reconnectDelay = reconnectDelay;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger _logger = logger;

    public async Task ReceiveAsync(ChannelWriter<ClockStatus> statuses, CancellationToken cancellationToken = default)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await ReceiveFromOneConnectionAsync(statuses, cancellationToken);
                LogReconnecting(_clockName, _reconnectDelay.TotalSeconds);
                await Task.Delay(_reconnectDelay, _timeProvider, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            statuses.TryComplete();
        }
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "Any failure of a connection is logged and followed by a reconnect; the service must keep running.")]
    private async Task ReceiveFromOneConnectionAsync(ChannelWriter<ClockStatus> statuses, CancellationToken cancellationToken)
    {
        var builder = new ClockStatusBuilder();
        try
        {
            await foreach (var clockEvent in _client.ReadAsync(_clockName, UserName, _clientVersion, cancellationToken))
            {
                if (clockEvent is ClockConnectedEvent connected)
                {
                    LogConnected(_clockName, connected.ServerVersion);
                }
                if (builder.Apply(clockEvent) && builder.Build() is { } status)
                {
                    LogStatusReceived(_clockName, status.Time);
                    statuses.TryWrite(status);
                }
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

    [LoggerMessage(Level = LogLevel.Debug, Message = "Clock {ClockName} status received: time is {Time}.")]
    private partial void LogStatusReceived(string clockName, string time);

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
