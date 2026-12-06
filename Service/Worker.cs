using System.Device.Gpio;
using System.IO.Ports;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Channels;
using Tellurian.Trains.ClockPulseApp.Service.Extensions;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;
using Tellurian.Trains.MeetingApp.Contracts;
using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

public sealed partial class Worker : BackgroundService
{
    public const string ServiceName = "Clock Integration Service";

    private static readonly string[] ResetCommands = ["-r", "-t"];
    private static readonly BoundedChannelOptions LatestStatusOnly = new(1)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = true
    };

    private readonly ILogger _logger;
    private readonly PulseGeneratorSettings _settings;
    private readonly PulseGenerator _pulseGenerator;

    public Worker(string[] args, IConfiguration configuration, IHostEnvironment environment, ILogger logger)
    {
        _logger = logger;
        var settings = GetSettings(configuration);
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        var commands = CommandLineArgs(args, settings.AnalogueClockStartTime.AsTimeOnly());

        if (commands.ResetOnStart)
        {
            LogAnalogueStartTime(commands.RestartTime);
        }

        var sinks = new List<IPulseSink>()
        {
            new LoggingSink(_logger)
        };
        if (!settings.SerialPulseSink.Disabled && SerialPort.GetPortNames().Contains(settings.SerialPulseSink.PortName))
        {
            sinks.Add(new SerialPortSink(settings.SerialPulseSink.PortName, _logger));
        }
        if (!settings.UdpBroadcastSink.Disabled && IPAddress.TryParse(settings.UdpBroadcastSink.IPAddress, out var iPAddress))
        {
            sinks.Add(new UdpBroadcastSink(new IPEndPoint(iPAddress, settings.UdpBroadcastSink.PortNumber), logger));
        }
        if (!settings.RpiRelayBoardPulseSink.Disabled && RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            sinks.Add(new RpiRelayBoardSink(new GpioController(), Enum.Parse<ClockStoppedPinUse>(settings.RpiRelayBoardPulseSink.ClockStoppedPinUse), logger));
        }
        if (!settings.ZNServerSink.Disabled)
        {
            sinks.Add(new ZNServerSink(settings.ZNServerSink, logger));
        }
        _pulseGenerator = new PulseGenerator(settings, sinks, _logger, commands.ResetOnStart, commands.RestartTime);
    }

    private static string? Version => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        LogStarted(ServiceName, Version);
        LogSettings(_settings);
        LogInstalledSinks(_pulseGenerator.InstalledSinksTypes);

        using var httpClient = new HttpClient { BaseAddress = new Uri(_settings.ClockServerHref) };
        var receiver = new ClockEventsReceiver(
            httpClient.CreateClockEventsClient(),
            _settings.ClockName,
            Version,
            TimeSpan.FromSeconds(_settings.ReconnectDelaySeconds),
            _logger);

        var statuses = Channel.CreateBounded<ClockStatus>(LatestStatusOnly);
        var receiving = receiver.ReceiveAsync(statuses.Writer, stoppingToken);
        try
        {
            await foreach (var status in statuses.Reader.ReadAllAsync(stoppingToken))
            {
                await _pulseGenerator.Update(status);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        await receiving;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        LogStopping(ServiceName);
        await base.StopAsync(cancellationToken);
        await _pulseGenerator.DisposeAsync();
        LogStopped(ServiceName);
    }

    private static (bool ResetOnStart, TimeOnly RestartTime) CommandLineArgs(string[] args, TimeOnly defaultStartTime)
    {
        var reset = args.Any(arg => arg.IsAnyOf(ResetCommands));
        var index = Array.IndexOf(args, "-t");
        TimeOnly? startTime = null;
        if (index > -1 && args.Length >= index) { startTime = args[index + 1].AsTimeOnly(); }
        return (reset, startTime ?? defaultStartTime);
    }

    private static PulseGeneratorSettings? GetSettings(IConfiguration configuration) =>
        configuration.GetSection(nameof(PulseGeneratorSettings))
             .Get<PulseGeneratorSettings>();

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
