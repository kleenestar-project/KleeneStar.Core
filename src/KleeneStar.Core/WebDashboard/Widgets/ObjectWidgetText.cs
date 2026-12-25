using System;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The texts the widgets cut to size.
    /// </summary>
    internal static class ObjectWidgetText
    {
        /// <summary>
        /// The length the opening of a post is cut to.
        /// </summary>
        private const int TeaserLength = 180;

        /// <summary>
        /// Cuts a text after a word near the teaser length.
        /// </summary>
        /// <param name="text">The plain text.</param>
        /// <returns>The opening, or <see langword="null"/> when the text is blank.</returns>
        public static string Shorten(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var flat = string.Join(" ", text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

            if (flat.Length <= TeaserLength)
            {
                return flat;
            }

            var cut = flat.LastIndexOf(' ', TeaserLength);

            return flat[..(cut > TeaserLength / 2 ? cut : TeaserLength)].TrimEnd(',', ';', ':', '.', ' ') + " …";
        }
    }
}
