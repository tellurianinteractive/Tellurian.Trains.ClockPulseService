namespace Tellurian.Trains.ClockPulseApp.Service;

// Required for every sink. Each method must complete within about 10 ms.
internal interface IPulseSink
{
    Task PositiveVoltageAsync();
    Task NegativeVoltageAsync();
    Task ZeroVoltageAsync();
}
