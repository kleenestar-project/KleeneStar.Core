using KleeneStar.Model.Entities;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebFragment.Profile
{
    /// <summary>
    /// Defines the regional settings supported by the profile form.
    /// </summary>
    internal static class ProfileRegionalFormats
    {
        // request scoped culture cache in WebExpress 2.0.3
        private static readonly FieldInfo _culture = typeof(RequestBase).GetField("_culture", BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>
        /// Applies the account preferences to translations and date formatting for this request.
        /// </summary>
        /// <remarks>
        /// WebExpress 2.0.3 resolves the browser culture before authentication and exposes only a getter.
        /// Updating the request cache leaves the shared browser culture and other requests unchanged.
        /// </remarks>
        /// <param name="request">The authenticated request.</param>
        /// <param name="account">The active account associated with the request.</param>
        public static void Apply(IRequest request, Model.Entities.Identity account)
        {
            if (request is not RequestBase || _culture?.FieldType != typeof(CultureInfo))
            {
                return;
            }

            var language = Languages.FirstOrDefault(x => x.Code == account.Language);
            var browser = request.Culture ?? CultureInfo.CurrentCulture;
            var culture = language is null || language.Code == browser.TwoLetterISOLanguageName
                ? browser
                : CultureInfo.GetCultureInfo($"{language.Code}-{language.Country}");
            if (culture == browser && culture.DateTimeFormat.FirstDayOfWeek == account.WeekStart.ToDayOfWeek()
                && !DatePatterns.Contains(account.DateFormat))
            {
                return;
            }

            var preferred = (CultureInfo)culture.Clone();
            preferred.DateTimeFormat.FirstDayOfWeek = account.WeekStart.ToDayOfWeek();
            if (DatePatterns.Contains(account.DateFormat))
            {
                // the date controls hand the pattern to the browser, which reads every character
                // literally: the slash stays unescaped and the separator it stands for is a slash
                preferred.DateTimeFormat.ShortDatePattern = account.DateFormat;
                if (account.DateFormat.Contains('/'))
                {
                    preferred.DateTimeFormat.DateSeparator = "/";
                }
            }

            _culture.SetValue(request, CultureInfo.ReadOnly(preferred));
        }

        /// <summary>
        /// Formats a stored UTC timestamp for the current account.
        /// </summary>
        /// <param name="request">The request supplying the caller and culture.</param>
        /// <param name="utc">The stored UTC timestamp.</param>
        /// <param name="pattern">The date and time format specifier.</param>
        /// <returns>The localized date or timestamp.</returns>
        public static string Format(IRequest request, DateTime utc, string pattern = "g")
        {
            var zoneId = CoreHub.IdentityManager.GetCurrentIdentity(request)?.TimeZone;
            var zone = !string.IsNullOrEmpty(zoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(zoneId, out var selected)
                ? selected : TimeZoneInfo.Local;

            return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone)
                .ToString(pattern, request?.Culture ?? CultureInfo.CurrentCulture);
        }

        /// <summary>
        /// Returns what the reader chose for moments the browser writes.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The time zone and the date pattern, each <see langword="null"/> when the
        /// browser decides.</returns>
        public static (string TimeZone, string Format) Preferences(IRequest request)
        {
            var account = request is null ? null : CoreHub.IdentityManager?.GetCurrentIdentity(request);
            var zone = account?.TimeZone;

            return
            (
                !string.IsNullOrEmpty(zone) && TimeZoneInfo.TryFindSystemTimeZoneById(zone, out _) ? zone : null,
                DatePatterns.Contains(account?.DateFormat) ? account.DateFormat : null
            );
        }

        /// <summary>
        /// Identifies a default choice in an HTML select element.
        /// </summary>
        public const string Automatic = "auto";

        /// <summary>
        /// Gets the languages for which the application ships interface translations.
        /// </summary>
        public static IReadOnlyList<UiLanguage> Languages { get; } =
            [.. UiLanguage.All.Where(x => x.Code is "de" or "en")];

        /// <summary>
        /// Gets the offered time zones as (IANA id, label) pairs.
        /// </summary>
        public static IReadOnlyList<(string Id, string Label)> TimeZones { get; } =
        [
            ("Europe/Berlin", "Europe/Berlin"),
            ("Europe/Vienna", "Europe/Vienna"),
            ("Europe/Zurich", "Europe/Zurich"),
            ("Europe/London", "Europe/London"),
            ("Europe/Lisbon", "Europe/Lisbon"),
            ("Europe/Madrid", "Europe/Madrid"),
            ("Europe/Paris", "Europe/Paris"),
            ("Europe/Rome", "Europe/Rome"),
            ("Europe/Warsaw", "Europe/Warsaw"),
            ("Europe/Helsinki", "Europe/Helsinki"),
            ("Europe/Kyiv", "Europe/Kyiv"),
            ("America/New_York", "America/New_York"),
            ("America/Chicago", "America/Chicago"),
            ("America/Denver", "America/Denver"),
            ("America/Los_Angeles", "America/Los_Angeles"),
            ("America/Sao_Paulo", "America/Sao_Paulo"),
            ("Asia/Jerusalem", "Asia/Jerusalem"),
            ("Asia/Dubai", "Asia/Dubai"),
            ("Asia/Kolkata", "Asia/Kolkata"),
            ("Asia/Singapore", "Asia/Singapore"),
            ("Asia/Tokyo", "Asia/Tokyo"),
            ("Australia/Sydney", "Australia/Sydney"),
            ("UTC", "UTC")
        ];

        /// <summary>
        /// Gets the offered date patterns, written the way .NET formats with them.
        /// </summary>
        public static IReadOnlyList<string> DatePatterns { get; } =
        [
            "dd.MM.yyyy",
            "yyyy-MM-dd",
            "dd/MM/yyyy",
            "MM/dd/yyyy",
            "d. MMMM yyyy"
        ];

        /// <summary>
        /// Formats the current UTC offset of the server time zone.
        /// </summary>
        /// <returns>The label of the automatic entry.</returns>
        public static string DescribeAutomaticTimeZone()
        {
            var local = TimeZoneInfo.Local;
            var offset = local.GetUtcOffset(DateTime.Now);
            var sign = offset < TimeSpan.Zero ? "-" : "+";

            return $"UTC{sign}{offset:hh\\:mm}";
        }

        /// <summary>
        /// Describes a date pattern by rendering a sample date with it, followed by the pattern
        /// itself, so the entry can be recognized without knowing the format letters.
        /// </summary>
        /// <param name="pattern">The .NET date pattern to describe.</param>
        /// <param name="culture">The culture used for the example.</param>
        /// <returns>The label of the pattern entry.</returns>
        public static string DescribeDatePattern(string pattern, CultureInfo culture)
        {
            var sample = new DateTime(2026, 5, 21);

            try
            {
                return $"{sample.ToString(pattern.Replace("/", "\\/"), culture)} ({pattern})";
            }
            catch (FormatException)
            {
                return pattern;
            }
        }
    }
}
