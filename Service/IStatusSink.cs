namespace Tellurian.Trains.ClockPulseApp.Service;

// ClockIsStoppedAsync is also called before the session starts and when it has ended.
// SessionIsCompletedAsync follows ClockIsStoppedAsync a few seconds after the session end.
// Each method must complete within about 100 ms.
internal interface IStatusSink
{
    Task ClockIsStartedAsync();
    Task ClockIsStoppedAsync();
    Task SessionIsCompletedAsync();
}
