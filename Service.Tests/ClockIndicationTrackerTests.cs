using Tellurian.Trains.ClockPulseApp.Service.Sinks;
using Tellurian.Trains.MeetingApp.Contracts.Events;
using static Tellurian.Trains.ClockPulseApp.Service.Tests.TestEvents;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

[TestClass]
internal sealed class ClockIndicationTrackerTests
{
    private readonly ClockIndicationTracker _target = new();

    [TestMethod]
    [DataRow(ClockState.Running, ClockIndication.Started)]
    [DataRow(ClockState.NotStarted, ClockIndication.Stopped)]
    [DataRow(ClockState.Stopped, ClockIndication.Stopped)]
    [DataRow(ClockState.Paused, ClockIndication.Stopped)]
    [DataRow(ClockState.Break, ClockIndication.Stopped)]
    [DataRow(ClockState.Completed, ClockIndication.Completed)]
    public void FirstStateGivesItsIndication(ClockState state, ClockIndication expected) =>
        Assert.AreEqual(expected, _target.Apply(State(state)));

    [TestMethod]
    public void StoppedStatesInARowGiveOneIndication()
    {
        Assert.AreEqual(ClockIndication.Stopped, _target.Apply(State(ClockState.Paused)));
        Assert.AreEqual(ClockIndication.None, _target.Apply(State(ClockState.Break)));
        Assert.AreEqual(ClockIndication.None, _target.Apply(State(ClockState.Stopped)));
        Assert.AreEqual(ClockIndication.Started, _target.Apply(State(ClockState.Running)));
    }

    [TestMethod]
    public void RealTimeClockCountsAsStopped()
    {
        Assert.AreEqual(ClockIndication.Started, _target.Apply(State(ClockState.Running)));
        Assert.AreEqual(ClockIndication.Stopped, _target.Apply(Configuration(isRealtime: true)));
        Assert.AreEqual(ClockIndication.Started, _target.Apply(Configuration(isRealtime: false)));
    }

    [TestMethod]
    public void ConfigurationBeforeAnyStateGivesNoIndication() =>
        Assert.AreEqual(ClockIndication.None, _target.Apply(Configuration()));
}
