using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Sinks;

// Turns state and configuration events into the started/stopped/completed indication of lamps and similar signals.
// Game time runs only in state Running and not on a real-time clock; every other state counts as stopped.
// Returns an indication only when it differs from the previous one.
internal sealed class ClockIndicationTracker
{
    private ClockState? _state;
    private bool _isRealtime;
    private ClockIndication _last = ClockIndication.None;

    public ClockIndication Apply(ClockStateEvent state)
    {
        _state = state.State;
        return Next();
    }

    public ClockIndication Apply(ClockConfigurationEvent configuration)
    {
        _isRealtime = configuration.IsRealtime;
        return Next();
    }

    private ClockIndication Next()
    {
        if (_state is not { } state) return ClockIndication.None;
        var current =
            state == ClockState.Completed ? ClockIndication.Completed :
            state == ClockState.Running && !_isRealtime ? ClockIndication.Started :
            ClockIndication.Stopped;
        if (current == _last) return ClockIndication.None;
        _last = current;
        return current;
    }
}
