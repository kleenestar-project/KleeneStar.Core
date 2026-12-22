using KleeneStar.Core.WebFragment.Profile;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The column templates the tables of KleeneStar share, so a state, a moment or a person
    /// looks the same in each of them. A table answers the value; its column says how it is shown.
    /// </summary>
    public static class TableTemplates
    {
        private const string SelectionPrefix = "wx-selection-";

        /// <summary>
        /// Returns the template that shows the value of an enumeration, for example a state, as a
        /// chip. The cell carries the name of the value.
        /// </summary>
        /// <typeparam name="T">The enumeration.</typeparam>
        /// <param name="request">The request, for the reader's language.</param>
        /// <param name="text">Returns the i18n key of a value; a value without one shows its name.</param>
        /// <param name="color">Returns the color of a value, as the selection fields use it or by
        /// its name; <see langword="null"/> for neutral chips.</param>
        /// <returns>The template.</returns>
        public static IRestApiTableColumnTemplate Values<T>(IRequest request, Func<T, string> text, Func<T, string> color = null)
            where T : struct, Enum
        {
            return new RestApiTableColumnTemplateChip("secondary")
            {
                Items = [.. Enum.GetValues<T>().Distinct().Select(x => new RestApiTableColumnTemplateItem
                {
                    Id = x.ToString(),
                    Text = text(x) is { } key ? I18N.Translate(request, key) : x.ToString(),
                    Color = ToChipColor(color?.Invoke(x))
                })]
            };
        }

        /// <summary>
        /// Returns the template for names that belong to a record, for example its groups. The
        /// cell carries one name or an array of names.
        /// </summary>
        /// <returns>The template.</returns>
        public static IRestApiTableColumnTemplate Names()
        {
            return new RestApiTableColumnTemplateChip("secondary");
        }

        /// <summary>
        /// Returns the template that shows a moment in the time zone and the date format of the
        /// reader's profile. The cell carries what <see cref="Moment(DateTime?)"/> returns.
        /// </summary>
        /// <param name="request">The request, for the reader.</param>
        /// <param name="seconds">Whether the time names the seconds.</param>
        /// <param name="relative">Whether the cell tells how long ago the moment was.</param>
        /// <returns>The template.</returns>
        public static IRestApiTableColumnTemplate Moments(IRequest request, bool seconds = false, bool relative = false)
        {
            var (zone, format) = ProfileRegionalFormats.Preferences(request);

            return new RestApiTableColumnTemplateDateTime
            {
                TimeZone = zone,
                Format = format,
                Seconds = seconds,
                Relative = relative
            };
        }

        /// <summary>
        /// Returns the same template for a table a page renders itself.
        /// </summary>
        /// <param name="request">The request, for the reader.</param>
        /// <param name="show">What of the moment is shown.</param>
        /// <param name="seconds">Whether the time names the seconds.</param>
        /// <param name="relative">Whether the cell tells how long ago the moment was.</param>
        /// <returns>The template.</returns>
        public static IControlTableTemplate PageMoments(IRequest request, TypeTableDateTime show = TypeTableDateTime.DateTime, bool seconds = false, bool relative = false)
        {
            var (zone, format) = ProfileRegionalFormats.Preferences(request);

            return new ControlTableTemplateDateTime
            {
                TimeZone = _ => zone,
                Format = _ => format,
                Show = _ => show,
                Seconds = _ => seconds,
                Relative = _ => relative
            };
        }

        /// <summary>
        /// Returns a column of a table a page renders itself.
        /// </summary>
        /// <param name="title">The title, translated.</param>
        /// <param name="template">The template, or <see langword="null"/> for plain text.</param>
        /// <returns>The column.</returns>
        public static IControlTableColumn PageColumn(string title, IControlTableTemplate template = null)
        {
            return template is null
                ? new ControlTableColumn { Title = _ => title }
                : new ControlTableColumnTemplate(null, template) { Title = _ => title };
        }

        /// <summary>
        /// Returns the content of a cell that carries a moment.
        /// </summary>
        /// <param name="moment">The moment (UTC).</param>
        /// <returns>The content.</returns>
        public static string Moment(DateTime? moment)
        {
            return ControlTableTemplateDateTime.ToValue(moment);
        }

        /// <summary>
        /// Returns the chip of a class with its icon, for a column of <see cref="Names"/>.
        /// </summary>
        /// <param name="class">The class.</param>
        /// <returns>The chip.</returns>
        public static RestApiTableCellChip Class(Class @class)
        {
            return new RestApiTableCellChip
            {
                Text = @class?.Name,
                Image = @class?.Icon?.Uri?.ToString()
            };
        }

        /// <summary>
        /// Returns the content of a cell that carries a person, for a column with a
        /// <see cref="RestApiTableColumnTemplateAvatar"/>.
        /// </summary>
        /// <param name="identity">The account, or <see langword="null"/>.</param>
        /// <param name="name">The name when there is no account.</param>
        /// <returns>The content.</returns>
        public static RestApiTableCellPerson Person(Identity identity, string name = null)
        {
            return new RestApiTableCellPerson
            {
                Text = identity?.Name ?? name,
                Image = ObjectBoardProjection.AvatarImage(identity)
            };
        }

        /// <summary>
        /// Returns the name a chip knows a color by.
        /// </summary>
        /// <param name="color">The class of a selection field, a name or a hex color.</param>
        /// <returns>The color, or <see langword="null"/> for the one of the column.</returns>
        internal static string ToChipColor(string color)
        {
            if (string.IsNullOrWhiteSpace(color))
            {
                return null;
            }

            return color.StartsWith(SelectionPrefix, StringComparison.Ordinal) ? color[SelectionPrefix.Length..] : color;
        }
    }
}
