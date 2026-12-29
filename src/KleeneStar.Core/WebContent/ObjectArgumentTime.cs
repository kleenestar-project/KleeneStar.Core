using KleeneStar.Core.WebManager;
using System;
using System.Globalization;

namespace KleeneStar.Core.WebContent
{
    /// <summary>
    /// Reads times out of arguments. A form can show a person what it understood, an argument
    /// cannot: what is not written in ISO 8601 is refused and never guessed.
    /// </summary>
    public static class ObjectArgumentTime
    {
        /// <summary>
        /// How a time is written, for the description of an argument.
        /// </summary>
        public const string Notation = "2027-01-15T14:00 in the time zone of the call, or with an offset (2027-01-15T14:00+01:00, 2027-01-15T13:00Z)";

        private static readonly string[] _moments = ["yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss"];

        /// <summary>
        /// Reads a time zone.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <param name="name">The argument.</param>
        /// <param name="fallback">The zone when none was given.</param>
        /// <returns>The zone.</returns>
        /// <exception cref="ObjectWriteException">There is no such zone.</exception>
        public static TimeZoneInfo Zone(IObjectArguments arguments, string name, TimeZoneInfo fallback)
        {
            var text = arguments.Text(name)?.Trim();

            if (string.IsNullOrEmpty(text))
            {
                return fallback;
            }

            return TimeZoneInfo.TryFindSystemTimeZoneById(text, out var zone)
                ? zone
                : throw new ObjectWriteException($"There is no time zone '{text}'. Name one like Europe/Berlin or UTC.");
        }

        /// <summary>
        /// Reads a day or a time.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <param name="name">The argument.</param>
        /// <returns>
        /// The value and whether it names a time of day, or <see langword="null"/> when it was
        /// not given. A value of the kind <see cref="DateTimeKind.Utc"/> is an instant, any other
        /// the time a clock in the zone of the call shows.
        /// </returns>
        /// <exception cref="ObjectWriteException">The text is neither.</exception>
        public static (DateTime Value, bool HasTime)? Read(IObjectArguments arguments, string name)
        {
            var text = arguments.Text(name)?.Trim();

            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            if (DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                return (day, false);
            }

            // a text without offset stays unspecified, one with an offset becomes UTC
            return DateTime.TryParseExact(text, _moments, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var moment)
                ? (moment, true)
                : throw new ObjectWriteException($"The argument '{name}' does not take '{text}'. Write a day as 2027-01-15 and a time as {Notation}.");
        }
    }
}
