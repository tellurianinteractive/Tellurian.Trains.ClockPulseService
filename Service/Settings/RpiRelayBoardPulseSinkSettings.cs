using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service.Settings;

internal sealed record RpiRelayBoardPulseSinkSettings
{
    public bool Disabled { get; init; } = true;
    public ClockStoppedPinUse ClockStoppedPinUse { get; init; } = ClockStoppedPinUse.RedGreen;
}
