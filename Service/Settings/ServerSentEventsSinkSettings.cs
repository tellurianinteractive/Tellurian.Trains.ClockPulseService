namespace Tellurian.Trains.ClockPulseApp.Service.Settings;

internal sealed record ServerSentEventsSinkSettings
{
    public bool Disabled { get; init; } = true;
    public string IPAddress { get; init; } = "255.255.255.255";
    public int PortNumber { get; init; } = 25502;
}
