namespace Tellurian.Trains.ClockPulseApp.Service;

// Gets the Fastclock time in 24-hour format, the first time it is known and then at each change,
// not affected by Use12HourClock. Each method must complete within about 100 ms.
internal interface ITimeSink
{
    Task TimeChangedAsync(TimeOnly time);
}
