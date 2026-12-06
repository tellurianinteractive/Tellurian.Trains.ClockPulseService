namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal interface ISerialPort : IDisposable
{
    string PortName { get; }
    bool DtrEnable { get; set; }
    bool RtsEnable { get; set; }
    void Open();
}
