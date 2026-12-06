namespace Tellurian.Trains.ClockPulseApp.Service.Extensions;

internal sealed record CommandLineOptions(bool ResetOnStart, TimeOnly RestartTime, string? InvalidStartTime = null);
