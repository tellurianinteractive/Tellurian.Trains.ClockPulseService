namespace Tellurian.Trains.ClockPulseApp.Service.Settings;

internal sealed record ZNServerSinkSettings
{
    public bool Disabled { get; init; } = true;
    public string DiscoveryIPAddress { get; init; } = "255.255.255.255";
    public int DiscoveryPort { get; init; } = 57111;
    public int DiscoverySeconds { get; init; } = 5;
    public string StationCode { get; init; } = "HBF";
    public string StationName { get; init; } = "Hauptbahnhof";

    public override string ToString() => $"ZNServer Discovery: {DiscoveryIPAddress}:{DiscoveryPort}, Station: {StationCode}";
}
