using System.IO.Ports;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal sealed class SerialPortAdapter(string portName) : ISerialPort
{
    private readonly SerialPort _port = new(portName) { Handshake = Handshake.None };

    public string PortName => _port.PortName;
    public bool DtrEnable { get => _port.DtrEnable; set => _port.DtrEnable = value; }
    public bool RtsEnable { get => _port.RtsEnable; set => _port.RtsEnable = value; }

    public void Open() => _port.Open();
    public void Dispose() => _port.Dispose();
}
