using System.Globalization;

namespace Tellurian.Trains.ClockPulseApp.Service.Extensions;

internal static class StringExtensionsForTime
{
    private const string TimeFormat = "HH:mm";

    extension(string? time)
    {
        public TimeOnly AsTimeOnly(bool use12Hour = false) =>
            time.TryAsTimeOnly(out var result, use12Hour)
                ? result
                : throw new FormatException($"'{time}' is not a time in {TimeFormat} format.");

        public bool TryAsTimeOnly(out TimeOnly result, bool use12Hour = false)
        {
            if (!TimeOnly.TryParseExact(time?.Trim(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out result)) return false;
            if (use12Hour) result = result.As12Hour();
            return true;
        }
    }
}
