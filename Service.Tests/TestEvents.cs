using Tellurian.Trains.MeetingApp.Contracts.Events;
using Tellurian.Trains.MeetingApp.Contracts.Models;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal static class TestEvents
{
    public const string ClockName = "Demo";

    public static ClockConnectedEvent Connected(string serverVersion = "4.0.1") => new(ClockName, serverVersion, "127.0.0.1", 10);

    public static ClockConfigurationEvent Configuration(bool isRealtime = false) =>
        new(isRealtime, 5, GameTime("06:00"), GameTime("18:00"), null!, null!, null, false);

    public static ClockStateEvent State(ClockState state) => new(state, null, null, null, null, null!);

    public static ClockMessageEvent Message(string text = "") => new(text);

    public static ClockTimeEvent Time(string time) => new(TimeKind.Game, GameTime(time));

    public static ClockTimeEvent RealTime(string time) => new(TimeKind.Real, new GameTime(0, Weekday.Monday, time));

    public static ClockHeartbeatEvent Heartbeat() => new(DateTimeOffset.UnixEpoch);

    public static ClockEvent[] Snapshot(ClockState state, string time) =>
        [Connected(), Configuration(), State(state), Message(), Time(time)];

    private static GameTime GameTime(string time) => new(1, Weekday.Monday, time);
}
