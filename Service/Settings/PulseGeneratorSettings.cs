using System.Globalization;
using System.Text;

namespace Tellurian.Trains.ClockPulseApp.Service.Settings;

internal sealed record PulseGeneratorSettings
{
    public string ClockName { get; init; } = "Demo";
    public string RemoteServerHref { get; init; } = "https://fastclock.azurewebsites.net";
    public string LocalServerHref { get; init; } = "http://localhost:5000";
    public bool UseRemoteClock { get; init; }
    public string AnalogueClockStartTime { get; init; } = "06:00";
    public bool Use12HourClock { get; init; }
    public bool FlipPolarity { get; init; }
    public int PulseDurationMilliseconds { get; init; } = 300;
    public int FastForwardIntervalMilliseconds { get; init; } = 500;
    public int ReconnectDelaySeconds { get; init; } = 5;
    public int SessionEndedIndicationSeconds { get; init; } = 5;
    public UdpBroadcastSettings UdpBroadcastSink { get; init; } = new();
    public SerialPulseSinkSettings SerialPulseSink { get; init; } = new();
    public RpiRelayBoardPulseSinkSettings RpiRelayBoardPulseSink { get; init; } = new();
    public ZNServerSinkSettings ZNServerSink { get; init; } = new();
    public ServerSentEventsSinkSettings ServerSentEventsSink { get; init; } = new();

    public string ClockServerHref => UseRemoteClock ? RemoteServerHref : LocalServerHref;

    public override string ToString()
    {
        var text = new StringBuilder(200);
        text.AppendLine(CultureInfo.InvariantCulture, $"Clock server: {ClockServerHref}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Clock name: {ClockName}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Reconnect delay: {ReconnectDelaySeconds} s");
        text.AppendLine(CultureInfo.InvariantCulture, $"Analogue clock start time: {AnalogueClockStartTime}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Use 12 hour clock: {Use12HourClock}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Pulse duration: {PulseDurationMilliseconds} ms");
        text.AppendLine(CultureInfo.InvariantCulture, $"Fast-forward interval: {FastForwardIntervalMilliseconds} ms");
        text.AppendLine(SerialPulseSink.ToString());
        return text.ToString();
    }
}
