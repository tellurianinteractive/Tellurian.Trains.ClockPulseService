using System.Net;
using System.Net.Sockets;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal sealed partial class UdpBroadcastSink(IPEndPoint broadcastEndpoint, TimeSpan sessionEndedIndication, TimeProvider timeProvider, ILogger logger)
    : IControlSink, IStatusSink, IPulseSink, IDisposable
{
    private static readonly byte[] Positive = "+"u8.ToArray();
    private static readonly byte[] Negative = "-"u8.ToArray();
    private static readonly byte[] Zero = "_"u8.ToArray();
    private static readonly byte[] Stopped = "-"u8.ToArray();
    private static readonly byte[] Started = "|"u8.ToArray();
    private static readonly byte[] Completed = "X"u8.ToArray();

    private readonly IPEndPoint _broadcastEndpoint = broadcastEndpoint;
    private readonly TimeSpan _sessionEndedIndication = sessionEndedIndication;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger _logger = logger;
    private readonly UdpClient _broadcaster = new() { EnableBroadcast = true };
    private readonly ClockIndicationTracker _indications = new();

    public Task PositiveVoltageAsync() => SendAsync(Positive);
    public Task NegativeVoltageAsync() => SendAsync(Negative);
    public Task ZeroVoltageAsync() => SendAsync(Zero);
    public Task StateChangedAsync(ClockStateEvent state) => IndicateAsync(_indications.Apply(state));
    public Task ConfigurationChangedAsync(ClockConfigurationEvent configuration) => IndicateAsync(_indications.Apply(configuration));

    public Task InitializeAsync(TimeOnly analogueStartTime)
    {
        LogStarted(_broadcastEndpoint);
        return Task.CompletedTask;
    }

    public Task CleanupAsync()
    {
        LogStopped(_broadcastEndpoint);
        return Task.CompletedTask;
    }

    public void Dispose() => _broadcaster.Dispose();

    private async Task IndicateAsync(ClockIndication indication)
    {
        switch (indication)
        {
            case ClockIndication.Started:
                await SendAsync(Started);
                break;
            case ClockIndication.Stopped:
                await SendAsync(Stopped);
                break;
            case ClockIndication.Completed:
                await SendAsync(Stopped);
                await Task.Delay(_sessionEndedIndication, _timeProvider);
                await SendAsync(Completed);
                break;
            case ClockIndication.None:
                break;
        }
    }

    private async Task SendAsync(byte[] message) => await _broadcaster.SendAsync(message, _broadcastEndpoint);

    [LoggerMessage(Level = LogLevel.Information, Message = "UDP broadcast started on {Endpoint}.")]
    private partial void LogStarted(IPEndPoint endpoint);

    [LoggerMessage(Level = LogLevel.Information, Message = "UDP broadcast stopped on {Endpoint}.")]
    private partial void LogStopped(IPEndPoint endpoint);
}
