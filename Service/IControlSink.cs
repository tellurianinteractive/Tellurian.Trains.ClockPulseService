using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

// InitializeAsync is called before the first pulse, CleanupAsync when the service stops.
// ConnectedAsync is called at each new connection to the clock server, HeartbeatAsync at each heartbeat from it.
// Each method must complete within about 100 ms.
internal interface IControlSink
{
    Task InitializeAsync(TimeOnly analogueStartTime);
    Task CleanupAsync();
    Task ConnectedAsync(ClockConnectedEvent connected) => Task.CompletedTask;
    Task HeartbeatAsync(ClockHeartbeatEvent heartbeat) => Task.CompletedTask;
}
