using System.Net;
using System.Net.Sockets;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal sealed partial class UdpBroadcastSink(IPEndPoint broadcastEndpoint, ILogger logger) : IControlSink, IStatusSink, IPulseSink, IDisposable
{
    private static readonly byte[] Positive = "+"u8.ToArray();
    private static readonly byte[] Negative = "-"u8.ToArray();
    private static readonly byte[] Zero = "_"u8.ToArray();
    private static readonly byte[] Stopped = "-"u8.ToArray();
    private static readonly byte[] Started = "|"u8.ToArray();
    private static readonly byte[] Completed = "X"u8.ToArray();

    private readonly IPEndPoint _broadcastEndpoint = broadcastEndpoint;
    private readonly ILogger _logger = logger;
    private readonly UdpClient _broadcaster = new() { EnableBroadcast = true };

    public Task PositiveVoltageAsync() => SendAsync(Positive);
    public Task NegativeVoltageAsync() => SendAsync(Negative);
    public Task ZeroVoltageAsync() => SendAsync(Zero);
    public Task ClockIsStartedAsync() => SendAsync(Started);
    public Task ClockIsStoppedAsync() => SendAsync(Stopped);
    public Task SessionIsCompletedAsync() => SendAsync(Completed);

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

    private async Task SendAsync(byte[] message) => await _broadcaster.SendAsync(message, _broadcastEndpoint);

    [LoggerMessage(Level = LogLevel.Information, Message = "UDP broadcast started on {Endpoint}.")]
    private partial void LogStarted(IPEndPoint endpoint);

    [LoggerMessage(Level = LogLevel.Information, Message = "UDP broadcast stopped on {Endpoint}.")]
    private partial void LogStopped(IPEndPoint endpoint);
}
