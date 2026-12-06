using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service;

// Called with each change of the clock's state, configuration and message, as sent by the clock server.
// A reconnect does not repeat unchanged events. Each method must complete within about 100 ms.
internal interface IStatusSink
{
    Task StateChangedAsync(ClockStateEvent state);
    Task ConfigurationChangedAsync(ClockConfigurationEvent configuration) => Task.CompletedTask;
    Task MessageChangedAsync(ClockMessageEvent message) => Task.CompletedTask;
}
