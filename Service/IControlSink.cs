namespace Tellurian.Trains.ClockPulseApp.Service;

// InitializeAsync is called before the first pulse, CleanupAsync when the service stops.
// Each method must complete within about 100 ms.
internal interface IControlSink
{
    Task InitializeAsync(TimeOnly analogueStartTime);
    Task CleanupAsync();
}
