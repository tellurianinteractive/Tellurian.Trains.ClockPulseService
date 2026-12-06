using System.Diagnostics.CodeAnalysis;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

// DTR high gives positive clock voltage and RTS high negative; with dtrOnly, DTR is used for both.
internal sealed partial class SerialPortSink(ISerialPort port, bool dtrOnly, ILogger logger) : IControlSink, IPulseSink, IDisposable
{
    private readonly ISerialPort _port = port;
    private readonly bool _dtrOnly = dtrOnly;
    private readonly ILogger _logger = logger;
    private bool _isOpen;

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The sink owns the adapter and disposes it in Dispose.")]
    public SerialPortSink(string portName, bool dtrOnly, ILogger logger) : this(new SerialPortAdapter(portName), dtrOnly, logger)
    {
    }

    public Task PositiveVoltageAsync() => SetLines(dtr: true, rts: false);

    public Task NegativeVoltageAsync() => _dtrOnly ? SetLines(dtr: true, rts: false) : SetLines(dtr: false, rts: true);

    public Task ZeroVoltageAsync() => SetLines(dtr: false, rts: false);

    public Task InitializeAsync(TimeOnly analogueStartTime)
    {
        try
        {
            _port.Open();
            _isOpen = true;
            LogStarted(_port.PortName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            LogOpenFailed(_port.PortName, ex);
        }
        return Task.CompletedTask;
    }

    public Task CleanupAsync()
    {
        _isOpen = false;
        _port.Dispose();
        LogStopped(_port.PortName);
        return Task.CompletedTask;
    }

    public void Dispose() => _port.Dispose();

    private Task SetLines(bool dtr, bool rts)
    {
        if (!_isOpen) return Task.CompletedTask;
        try
        {
            _port.DtrEnable = dtr;
            _port.RtsEnable = rts;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            LogLineFailed(_port.PortName, ex);
        }
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Serial port pulse sink started on {PortName}.")]
    private partial void LogStarted(string portName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Serial port pulse sink stopped on {PortName}.")]
    private partial void LogStopped(string portName);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Serial port {PortName} could not be opened.")]
    private partial void LogOpenFailed(string portName, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Serial port {PortName} failed to set DTR/RTS.")]
    private partial void LogLineFailed(string portName, Exception exception);
}
