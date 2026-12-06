using System.Device.Gpio;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

internal sealed class GpioControllerAdapter : IGpioController
{
    private readonly GpioController _controller = new();

    public void OpenPin(int pinNumber, PinMode pinMode, PinValue pinValue) => _controller.OpenPin(pinNumber, pinMode, pinValue);
    public void Write(int pinNumber, PinValue pinValue) => _controller.Write(pinNumber, pinValue);
    public void ClosePin(int pinNumber) => _controller.ClosePin(pinNumber);
    public bool IsPinOpen(int pinNumber) => _controller.IsPinOpen(pinNumber);
    public void Dispose() => _controller.Dispose();
}
