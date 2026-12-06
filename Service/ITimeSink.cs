using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

// Called with each change of the time the clock shows, game time or real time, as sent by the clock server:
// not affected by Use12HourClock or by the analogue clocks. Each method must complete within about 100 ms.
internal interface ITimeSink
{
    Task TimeChangedAsync(ClockTimeEvent time);
}
