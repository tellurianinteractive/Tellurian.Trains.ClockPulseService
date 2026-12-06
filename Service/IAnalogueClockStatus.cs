namespace Tellurian.Trains.ClockPulseApp.Service;

// Each method must complete within about 100 ms.
internal interface IAnalogueClockStatus
{
    Task AnalogueClocksAreFastForwardingAsync();
    Task AnalogueClocksStoppedFastForwardingAsync();
}
