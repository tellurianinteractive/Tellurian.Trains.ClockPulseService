using Tellurian.Trains.ClockPulseApp.Service.Extensions;

namespace Tellurian.Trains.ClockPulseApp.Service.Settings;

internal sealed record SerialPulseSinkSettings
{
    public bool Disabled { get; init; } = true;
    public string PortName { get; init; } = string.Empty;
    public bool DtrOnly { get; init; }

    public override string ToString() =>
        PortName.IsValidSerialPortName() ? $"Serial pulse sink: {PortName}" : string.Empty;
}
