using System.Device.Gpio;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed class TestGpioController : IGpioController
{
    private readonly HashSet<int> _openPins = [];
    private readonly List<PinWrite> _writes = [];

    public IReadOnlyList<PinWrite> Writes => _writes;
    public bool IsDisposed { get; private set; }

    public void OpenPin(int pinNumber, PinMode pinMode, PinValue pinValue) => _openPins.Add(pinNumber);
    public void ClosePin(int pinNumber) => _openPins.Remove(pinNumber);
    public bool IsPinOpen(int pinNumber) => _openPins.Contains(pinNumber);
    public void Write(int pinNumber, PinValue pinValue) => _writes.Add(new(pinNumber, pinValue));
    public void Dispose() => IsDisposed = true;
}
