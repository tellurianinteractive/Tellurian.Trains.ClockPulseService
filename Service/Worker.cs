using System.IO.Ports;
using System.Net;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;
using Tellurian.Trains.ClockPulseApp.Service.Settings;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;
using Tellurian.Trains.MeetingApp.Contracts;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

internal sealed partial class Worker(string[] args, IOptions<PulseGeneratorSettings> options, TimeProvider timeProvider, ILogger logger) : BackgroundService
{
    public const string ServiceName = "Clock Integration Service";

    private static readonly BoundedChannelOptions LatestStatusOnly = new(1)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = true
    };

    private readonly string[] _args = args;
    private readonly PulseGeneratorSettings _settings = options.Value;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly ILogger _logger = logger;

    private static string? Version => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        LogStopping(ServiceName);
        await base.StopAsync(cancellationToken);
        LogStopped(ServiceName);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(ServiceName, Version);
        LogSettings(_settings);

        var startOptions = _args.AsCommandLineOptions(_settings.AnalogueClockStartTime.AsTimeOnly());
        if (startOptions.InvalidStartTime is not null) LogInvalidStartTime(startOptions.InvalidStartTime, startOptions.RestartTime);
        if (startOptions.ResetOnStart) LogAnalogueStartTime(startOptions.RestartTime);

        await using var pulseGenerator = new PulseGenerator(_settings, CreateSinks(), startOptions, PulseGenerator.AnalogueTimeFileName, _timeProvider, _logger);
        LogInstalledSinks(pulseGenerator.InstalledSinksTypes);

        using var httpClient = new HttpClient { BaseAddress = new Uri(_settings.ClockServerHref) };
        var receiver = new ClockEventsReceiver(
            httpClient.CreateClockEventsClient(),
            _settings.ClockName,
            Version,
            TimeSpan.FromSeconds(_settings.ReconnectDelaySeconds),
            _timeProvider,
            _logger);

        var statuses = Channel.CreateBounded<ClockStatus>(LatestStatusOnly);
        var receiving = receiver.ReceiveAsync(statuses.Writer, stoppingToken);
        try
        {
            await foreach (var status in statuses.Reader.ReadAllAsync(stoppingToken))
            {
                await UpdateAsync(pulseGenerator, status, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        await receiving;
    }

    [SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "A failing status update is logged and the next status is processed; the service must keep running.")]
    private async Task UpdateAsync(PulseGenerator pulseGenerator, ClockStatus status, CancellationToken cancellationToken)
    {
        try
        {
            await pulseGenerator.UpdateAsync(status, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogUpdateFailed(_settings.ClockName, status.Time, ex);
        }
    }

    private List<IPulseSink> CreateSinks()
    {
        List<IPulseSink> sinks = [new LoggingSink(_logger)];
        var serial = _settings.SerialPulseSink;
        if (!serial.Disabled && SerialPort.GetPortNames().Contains(serial.PortName))
        {
            sinks.Add(new SerialPortSink(serial.PortName, serial.DtrOnly, _logger));
        }
        var udp = _settings.UdpBroadcastSink;
        if (!udp.Disabled && IPAddress.TryParse(udp.IPAddress, out var address))
        {
            sinks.Add(new UdpBroadcastSink(new IPEndPoint(address, udp.PortNumber), _logger));
        }
        if (!_settings.RpiRelayBoardPulseSink.Disabled && OperatingSystem.IsLinux())
        {
            sinks.Add(new RpiRelayBoardSink(_settings.RpiRelayBoardPulseSink.ClockStoppedPinUse, _timeProvider, _logger));
        }
        if (!_settings.ZNServerSink.Disabled)
        {
            sinks.Add(new ZNServerSink(_settings.ZNServerSink, _timeProvider, _logger));
        }
        return sinks;
    }
    [LoggerMessage(Level = LogLevel.Error, Message = "Clock {ClockName} status at {Time} could not be processed.")]
    private partial void LogUpdateFailed(string clockName, string? time, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Start time {InvalidTime} is not a valid HH:mm time; using {Time}.")]
    private partial void LogInvalidStartTime(string invalidTime, TimeOnly time);

    [LoggerMessage(Level = LogLevel.Information, Message = "Using starting analogue time {Time}.")]
    private partial void LogAnalogueStartTime(TimeOnly time);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Service} version {Version} started.")]
    private partial void LogStarted(string service, string? version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Settings: {Settings}")]
    private partial void LogSettings(PulseGeneratorSettings settings);

    [LoggerMessage(Level = LogLevel.Information, Message = "Installed sinks: {Sinks}")]
    private partial void LogInstalledSinks(IEnumerable<string> sinks);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stopping {Service}...")]
    private partial void LogStopping(string service);

    [LoggerMessage(Level = LogLevel.Information, Message = "Stopped {Service}.")]
    private partial void LogStopped(string service);
}
