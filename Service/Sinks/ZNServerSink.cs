using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;
using Tellurian.Trains.ClockPulseApp.Service.Settings;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

// Sends game time only: real time and pulses for the analogue clocks are ignored.
internal sealed partial class ZNServerSink : IPulseSink, IControlSink, ITimeSink, IAsyncDisposable
{
    private const string DiscoveryRequest = "ZNSERVER?";
    private const string DiscoveryResponsePrefix = "ZNSERVERPORT:";
    private const string TimeFormat = "HH:mm";

    // Windows reports an ICMP "port unreachable" as a failed receive on the UDP socket; this IOCTL turns that off.
    private const int SioUdpConnectionReset = unchecked((int)0x9800000C);

    private static readonly TimeSpan DiscoveryAttemptTimeout = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan ConnectionCheckInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromMinutes(5);

    private readonly ZNServerSinkSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger _logger;
    private readonly UdpClient _client;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Lock _stateLock = new();
    private readonly CancellationTokenSource _stopping = new();
    private IPEndPoint? _serverEndPoint;
    private DateTimeOffset _lastMessageTime;
    private TimeOnly? _lastTime;
    private Task _monitoring = Task.CompletedTask;
    private bool _isDisposed;

    public ZNServerSink(ZNServerSinkSettings settings, TimeProvider timeProvider, ILogger logger)
    {
        _settings = settings;
        _timeProvider = timeProvider;
        _logger = logger;
        _client = new UdpClient { EnableBroadcast = true };
        if (OperatingSystem.IsWindows())
        {
            _client.Client.IOControl(SioUdpConnectionReset, [0, 0, 0, 0], null);
        }
    }

    public Task PositiveVoltageAsync() => Task.CompletedTask;
    public Task NegativeVoltageAsync() => Task.CompletedTask;
    public Task ZeroVoltageAsync() => Task.CompletedTask;

    public async Task InitializeAsync(TimeOnly analogueStartTime)
    {
        if (_settings.Disabled) return;
        LogInitializing(_settings.StationCode);
        await WithLockAsync(DiscoverAsync, _stopping.Token);
        _monitoring = MonitorConnectionAsync(_stopping.Token);
    }

    public async Task CleanupAsync()
    {
        await _stopping.CancelAsync();
        await _monitoring;
        LogCleanedUp(_settings.StationCode);
    }

    // Never waits for a discovery in progress, which can take seconds: it sends the latest time when it finds the server.
    public async Task TimeChangedAsync(ClockTimeEvent time)
    {
        if (time.Kind != TimeKind.Game) return;
        if (!time.Time.Time.TryAsTimeOnly(out var gameTime))
        {
            LogInvalidTime(time.Time.Time);
            return;
        }
        LastTime = gameTime;
        if (!await _lock.WaitAsync(0)) return;
        try
        {
            await SendTimeAsync(_stopping.Token);
        }
        catch (OperationCanceledException) when (_stopping.IsCancellationRequested)
        {
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_isDisposed) return;
        _isDisposed = true;
        await _stopping.CancelAsync();
        await _monitoring;
        _client.Dispose();
        _lock.Dispose();
        _stopping.Dispose();
    }

    private TimeOnly? LastTime
    {
        get { lock (_stateLock) return _lastTime; }
        set { lock (_stateLock) _lastTime = value; }
    }

    private DateTimeOffset LastMessageTime
    {
        get { lock (_stateLock) return _lastMessageTime; }
        set { lock (_stateLock) _lastMessageTime = value; }
    }

    private async Task WithLockAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        try
        {
            await _lock.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return;
        }
        try
        {
            await action(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task DiscoverAsync(CancellationToken cancellationToken)
    {
        _serverEndPoint = null;
        var request = Encoding.UTF8.GetBytes(DiscoveryRequest);
        var discoveryEndPoint = new IPEndPoint(IPAddress.Parse(_settings.DiscoveryIPAddress), _settings.DiscoveryPort);
        var deadline = _timeProvider.GetUtcNow().AddSeconds(_settings.DiscoverySeconds);
        try
        {
            while (_timeProvider.GetUtcNow() < deadline)
            {
                await _client.SendAsync(request, discoveryEndPoint, cancellationToken);
                if (await ReceiveAsync(cancellationToken) is not { } response) continue;

                var text = Encoding.UTF8.GetString(response.Buffer);
                if (!text.StartsWith(DiscoveryResponsePrefix, StringComparison.Ordinal)) continue;
                if (!int.TryParse(text.AsSpan(DiscoveryResponsePrefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var port))
                {
                    LogInvalidDiscoveryResponse(text);
                    continue;
                }
                _serverEndPoint = new IPEndPoint(response.RemoteEndPoint.Address, port);
                LogDiscovered(_serverEndPoint);
                await SendAsync($"ID:{_settings.StationCode},{_settings.StationName}\r\n", cancellationToken);
                await SendLatestTimeAsync(cancellationToken);
                return;
            }
            LogNoServerResponse(discoveryEndPoint, _settings.DiscoverySeconds);
        }
        catch (SocketException ex)
        {
            _serverEndPoint = null;
            LogDiscoveryFailed(discoveryEndPoint, ex);
        }
    }

    private async Task<UdpReceiveResult?> ReceiveAsync(CancellationToken cancellationToken)
    {
        using var attemptTimeout = new CancellationTokenSource(DiscoveryAttemptTimeout, _timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(attemptTimeout.Token, cancellationToken);
        try
        {
            return await _client.ReceiveAsync(linked.Token);
        }
        catch (OperationCanceledException) when (attemptTimeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    private async Task SendTimeAsync(CancellationToken cancellationToken)
    {
        if (_serverEndPoint is null) return;
        try
        {
            await SendLatestTimeAsync(cancellationToken);
        }
        catch (SocketException ex)
        {
            LogSendFailed(_serverEndPoint, ex);
            _serverEndPoint = null;
        }
    }

    // Sends again if the time changed while sending: a time change that found the lock busy is not lost.
    private async Task SendLatestTimeAsync(CancellationToken cancellationToken)
    {
        TimeOnly? sent = null;
        while (LastTime is { } latest && latest != sent)
        {
            await SendAsync(TimeMessage(latest), cancellationToken);
            sent = latest;
        }
    }

    private async Task SendAsync(string message, CancellationToken cancellationToken)
    {
        if (_serverEndPoint is null) return;
        await _client.SendAsync(Encoding.UTF8.GetBytes(message), _serverEndPoint, cancellationToken);
        LastMessageTime = _timeProvider.GetUtcNow();
        LogSent(message);
    }

    private async Task MonitorConnectionAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(ConnectionCheckInterval, _timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                if (_serverEndPoint is not null && _timeProvider.GetUtcNow() - LastMessageTime < ConnectionTimeout) continue;
                LogRediscovering(_settings.StationCode);
                await WithLockAsync(DiscoverAsync, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static string TimeMessage(TimeOnly time) => $"UHR:{time.ToString(TimeFormat, CultureInfo.InvariantCulture)}";

    [LoggerMessage(Level = LogLevel.Information, Message = "ZNServer sink for station {StationCode} initializing.")]
    private partial void LogInitializing(string stationCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "ZNServer sink for station {StationCode} cleaned up.")]
    private partial void LogCleanedUp(string stationCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "ZNServer discovered at {EndPoint}.")]
    private partial void LogDiscovered(IPEndPoint endPoint);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Received invalid port in ZNServer response: {Response}")]
    private partial void LogInvalidDiscoveryResponse(string response);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No ZNServer response from {EndPoint} within {Seconds} s.")]
    private partial void LogNoServerResponse(IPEndPoint endPoint, int seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "ZNServer discovery on {EndPoint} failed.")]
    private partial void LogDiscoveryFailed(IPEndPoint endPoint, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Sending to ZNServer {EndPoint} failed; it will be discovered again.")]
    private partial void LogSendFailed(IPEndPoint endPoint, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Game time {Time} is not a valid HH:mm time; not sent to ZNServer.")]
    private partial void LogInvalidTime(string time);

    [LoggerMessage(Level = LogLevel.Debug, Message = "ZNServer message sent: {Message}")]
    private partial void LogSent(string message);

    [LoggerMessage(Level = LogLevel.Information, Message = "ZNServer for station {StationCode} not connected, or nothing sent for a while; discovering again.")]
    private partial void LogRediscovering(string stationCode);
}
