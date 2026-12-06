namespace Tellurian.Trains.ClockPulseApp.Service.Extensions;

internal static class TimeOnlyExtensions
{
    private const int MinutesPer12Hours = 12 * 60;

    extension(TimeOnly time)
    {
        public TimeOnly AddOneMinute(bool is12Hour = false) =>
            is12Hour && time.Hour == 12 && time.Minute == 59 ? new TimeOnly(1, 0) :
            time.AddMinutes(1);

        public bool IsOneMinuteAfter(TimeOnly other, bool is12Hour = false) =>
            time.MinutesUntil(other, is12Hour) == 1;

        public bool IsInSyncWith(TimeOnly other, bool is12Hour = false) =>
            time.MinutesUntil(other, is12Hour) == 0;

        public string AsString(bool is12Hour = false) =>
            is12Hour && time.Hour == 0 ? $"12:{time.Minute:00}" :
            is12Hour && time.Hour > 12 ? $"{time.Hour - 12:00}:{time.Minute:00}" :
            $"{time.Hour:00}:{time.Minute:00}";

        public TimeOnly As12Hour() =>
            time.Hour == 0 ? time.AddHours(12) :
            time.Hour > 12 ? time.AddHours(-12) :
            time;

        private int MinutesUntil(TimeOnly other, bool is12Hour)
        {
            var minutes = (int)(other - time).TotalMinutes;
            return is12Hour ? minutes % MinutesPer12Hours : minutes;
        }
    }
}
