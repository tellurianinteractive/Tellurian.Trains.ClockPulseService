using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed class TestSerialPort(Exception? openFailure = null) : ISerialPort
{
    private readonly Exception? _openFailure = openFailure;

    public string PortName => "COM9";
    public bool DtrEnable { get; set; }
    public bool RtsEnable { get; set; }
    public bool IsOpen { get; private set; }

    public void Open()
    {
        if (_openFailure is not null) throw _openFailure;
        IsOpen = true;
    }

    public void Dispose() => IsOpen = false;
}
