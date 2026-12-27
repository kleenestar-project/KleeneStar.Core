using KleeneStar.Model.Entities;
using System;
using System.Globalization;

namespace KleeneStar.Core.WebDataImport
{
    /// <summary>
    /// Computes when a scheduled import is due.
    /// </summary>
    public static class ImportSchedule
    {
        /// <summary>The shortest interval in minutes.</summary>
        public const int MinimumInterval = 5;

        /// <summary>
        /// Returns the next run after a moment.
        /// </summary>
        /// <param name="definition">The import.</param>
        /// <param name="after">The moment (UTC).</param>
        /// <param name="zone">The time zone of the times of day; the server's when null.</param>
        /// <returns>The next run (UTC), or null for an import without a schedule in force.</returns>
        public static DateTime? Next(ImportDefinition definition, DateTime after, TimeZoneInfo zone = null)
        {
            if (!definition.Enabled || definition.Schedule == ImportScheduleKind.Manual)
            {
                return null;
            }

            if (definition.Schedule == ImportScheduleKind.Interval)
            {
                return after.AddMinutes(Math.Max(MinimumInterval, definition.IntervalMinutes));
            }

            if (!TryParseTime(definition.TimeOfDay, out var time))
            {
                return null;
            }

            zone ??= TimeZoneInfo.Local;

            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(after, DateTimeKind.Utc), zone);

            for (var day = 0; day <= 8; day++)
            {
                var candidate = DateTime.SpecifyKind(local.Date.AddDays(day) + time, DateTimeKind.Unspecified);

                if (definition.Schedule == ImportScheduleKind.Weekly && candidate.DayOfWeek != definition.Weekday)
                {
                    continue;
                }

                // a time the clocks skip in spring runs an hour later
                if (zone.IsInvalidTime(candidate))
                {
                    candidate = candidate.AddHours(1);
                }

                var utc = TimeZoneInfo.ConvertTimeToUtc(candidate, zone);

                if (utc > after)
                {
                    return utc;
                }
            }

            return null;
        }

        /// <summary>
        /// Parses a time of day written HH:mm.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="time">The time.</param>
        /// <returns>True when it is one.</returns>
        public static bool TryParseTime(string text, out TimeSpan time)
        {
            return TimeSpan.TryParseExact(text?.Trim(), [@"h\:mm", @"hh\:mm"], CultureInfo.InvariantCulture, out time);
        }
    }
}
