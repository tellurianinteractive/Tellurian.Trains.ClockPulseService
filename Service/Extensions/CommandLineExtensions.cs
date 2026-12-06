using System.Globalization;

namespace Tellurian.Trains.ClockPulseApp.Service.Extensions;

internal sealed record CommandLineOptions(bool ResetOnStart, TimeOnly RestartTime, string? InvalidStartTime = null);

internal static class CommandLineExtensions
{
    private const string ResetOption = "-r";
    private const string TimeOption = "-t";
    private const string TimeFormat = "HH:mm";

    extension(string[] args)
    {
        public CommandLineOptions AsCommandLineOptions(TimeOnly defaultStartTime)
        {
            var reset = args.Any(arg => arg.IsAnyOf([ResetOption, TimeOption]));
            var timeIndex = Array.FindIndex(args, arg => arg.IsAnyOf([TimeOption])) + 1;
            if (timeIndex == 0 || timeIndex >= args.Length)
            {
                return new(reset, defaultStartTime);
            }
            var time = args[timeIndex];
            return TimeOnly.TryParseExact(time, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var startTime)
                ? new(reset, startTime)
                : new(reset, defaultStartTime, time);
        }
    }
}
