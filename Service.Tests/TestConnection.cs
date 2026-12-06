using Tellurian.Trains.MeetingApp.Contracts.Events;

namespace Tellurian.Trains.ClockPulseApp.Service.Tests;

internal sealed record TestConnection(IReadOnlyList<ClockEvent> Events, Exception? Failure = null);
