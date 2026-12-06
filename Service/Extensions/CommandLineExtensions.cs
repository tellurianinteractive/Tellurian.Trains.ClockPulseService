namespace Tellurian.Trains.ClockPulseApp.Service.Extensions;

internal static class CommandLineExtensions
{
    private const string ResetOption = "-r";
    private const string TimeOption = "-t";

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
            return time.TryAsTimeOnly(out var startTime)
                ? new(reset, startTime)
                : new(reset, defaultStartTime, time);
        }
    }
}
