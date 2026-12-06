namespace Tellurian.Trains.ClockPulseApp.Service.Settings;

internal sealed record UdpBroadcastSettings
{
    public bool Disabled { get; init; } = true;
    public string IPAddress { get; init; } = string.Empty;
    public int PortNumber { get; init; }
}
