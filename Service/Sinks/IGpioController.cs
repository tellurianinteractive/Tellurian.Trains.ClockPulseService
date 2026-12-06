using System.Device.Gpio;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal interface IGpioController : IDisposable
{
    void OpenPin(int pinNumber, PinMode pinMode, PinValue pinValue);
    void Write(int pinNumber, PinValue pinValue);
    void ClosePin(int pinNumber);
    bool IsPinOpen(int pinNumber);
}
