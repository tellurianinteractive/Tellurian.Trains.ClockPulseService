using Tellurian.Trains.MeetingApp.Contracts;

namespace Tellurian.Trains.ClockPulseApp.Service.Extensions;

internal static class ClockStatusExtensions
{
    extension(ClockStatus status)
    {
        public bool WasStopped(ClockStatus? previous) =>
            previous is not null && previous.IsRunning && !status.IsRunning || status.IsCompleted || status.IsRealtime || status.IsPaused || status.IsUnavailable;

        public bool WasStarted(ClockStatus? previous) =>
            (previous is null || !previous.IsRunning) && status.IsRunning && !status.IsRealtime && !status.IsPaused && !status.IsUnavailable;
    }
}
