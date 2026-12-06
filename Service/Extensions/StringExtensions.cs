namespace Tellurian.Trains.ClockPulseApp.Service.Extensions;

internal static class StringExtensions
{
    extension(string? value)
    {
        public bool IsAnyOf(IEnumerable<string> values) =>
            value is not null && values.Contains(value, StringComparer.OrdinalIgnoreCase);
    }
}
