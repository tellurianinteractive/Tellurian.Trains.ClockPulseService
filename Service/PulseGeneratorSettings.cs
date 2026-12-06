using System.Text;
using Tellurian.Trains.ClockPulseApp.Service.Sinks;

namespace Tellurian.Trains.ClockPulseApp.Service;

public sealed class PulseGeneratorSettings
{
    public string ClockName { get; set; } = "Demo";
    public string RemoteServerHref { get; set; } = "https://fastclock.azurewebsites.net";
    public string LocalServerHref { get; set; } = "http://localhost:5000";
    public bool UseRemoteClock { get; set; }
    public string ClockServerHref => UseRemoteClock ? RemoteServerHref : LocalServerHref;
    public string AnalogueClockStartTime { get; set; } = "06:00";
    public bool Use12HourClock { get; set; } = false;
    public bool FlipPolarity { get; set; } = false;
    public int PulseDurationMilliseconds { get; init; }
    public int FastForwardIntervalMilliseconds { get; init; }
    public int ReconnectDelaySeconds { get; init; } = 5;
    public int SessionEndedIndicationSeconds { get; init; } = 5;
    public UdpBroadcastSettings UdpBroadcastSink { get; set; } = new();
    public SerialPulseSinkSettings SerialPulseSink { get; init; } = new();
    public RpiRelayBoardPulseSinkSettings RpiRelayBoardPulseSink { get; init; } = new();
    public ZNServerSinkSettings ZNServerSink { get; init; } = new();
    public override string ToString()
    {
        var text = new StringBuilder(200);
        text.AppendLine($"Clock server: {ClockServerHref}");
        text.AppendLine($"Clock name: {ClockName}");
        text.AppendLine($"Reconnect delay: {ReconnectDelaySeconds} s");
        text.AppendLine($"Analogue clock start time: {AnalogueClockStartTime}");
        text.AppendLine($"Use 12 hour clock: {Use12HourClock}");
        text.AppendLine($"Pulse duration: {PulseDurationMilliseconds} ms");
        text.AppendLine($"Fast-forward interval: {FastForwardIntervalMilliseconds} ms");
        text.AppendLine(SerialPulseSink.ToString());
        return text.ToString();
    }
}

public sealed class UdpBroadcastSettings
{
    public bool Disabled { get; set; } = true;
    public string IPAddress { get; set; } = string.Empty;
    public int PortNumber { get; set; }
}

public sealed class SerialPulseSinkSettings
{
    public bool Disabled { get; set; } = true;
    public string PortName { get; set; } = string.Empty;

    public override string ToString() =>
        PortName.IsValidSerialPortName() ? $"Serial pulse sink: {PortName}" : string.Empty;
}

public sealed class RpiRelayBoardPulseSinkSettings
{
    public bool Disabled { get; set; } = true;
    public string ClockStoppedPinUse { get; set; } = Sinks.ClockStoppedPinUse.RedGreen.ToString();
    public override string ToString() => "RPI Relay Board: no specific setting";
}

public sealed class ZNServerSinkSettings
{
    public bool Disabled { get; set; } = true;
    public string DiscoveryIPAddress { get; set; } = "255.255.255.255";
    public int DiscoveryPort { get; set; } = 57111;
    public string StationCode { get; set; } = "HBF"; // 3-letter station code
    public string StationName { get; set; } = "Hauptbahnhof"; // Full station name

    public override string ToString() => $"ZNServer Discovery: {DiscoveryIPAddress}:{DiscoveryPort}, Station: {StationCode}";
}


