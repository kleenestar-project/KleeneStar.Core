using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Resolves the defining classes displayed by class structure overviews.
    /// </summary>
    public static class ClassStructureScope
    {
        /// <summary>
        /// Renders the defining class name as a badge.
        /// </summary>
        /// <param name="name">The name of the class that defines the row.</param>
        /// <returns>The table cell containing the class badge.</returns>
        internal static RestApiTableCell CreateDefiningClassCell(string name)
        {
            return new RestApiTableCell { Content = CreateSourceBadge(name).ToString(), Html = true };
        }

        /// <summary>
        /// Identifies the source of a class definition or an inherited permission.
        /// </summary>
        /// <param name="source">The display text for the defining class or workspace.</param>
        /// <returns>The source badge with its text encoded for HTML.</returns>
        internal static IHtmlNode CreateSourceBadge(string source)
        {
            return new HtmlElementTextSemanticsSpan(new HtmlText(source))
            {
                Class = "badge rounded-pill text-bg-info"
            };
        }

        /// <summary>
        /// Lifts the paging of a class structure query. The rows of such a table are ordered
        /// by what their cells show, which the database cannot do, so every matching row is
        /// built and <see cref="Page"/> cuts the page after ordering.
        /// </summary>
        /// <typeparam name="T">The entity of the table.</typeparam>
        /// <param name="query">The query with the requested page.</param>
        /// <param name="skip">The number of rows the page skips, or null for none.</param>
        /// <param name="take">The number of rows of the page, or null for all.</param>
        /// <returns>The query without paging.</returns>
        public static IQuery<T> Unpaged<T>(IQuery<T> query, out int? skip, out int? take)
            where T : IIndexItem
        {
            skip = query.Skip;
            take = query.Take;

            return skip is null && take is null ? query : query.WithPaging(0, int.MaxValue);
        }

        /// <summary>
        /// Orders the rows of a class structure table by the column the request names in
        /// <c>o</c> (direction <c>d</c>), cuts the requested page and aligns the cells with the
        /// requested column layout. A column is ordered by the text its cells show, numbers by
        /// their value; rows without an order keep the order they were built in.
        /// </summary>
        /// <param name="rows">The rows of every matching entry, cells in the default column order.</param>
        /// <param name="skip">The number of rows the page skips, or null for none.</param>
        /// <param name="take">The number of rows of the page, or null for all.</param>
        /// <param name="defaults">The default column definitions.</param>
        /// <param name="columns">The requested column definitions.</param>
        /// <param name="request">The request naming the order.</param>
        /// <returns>The rows of the page.</returns>
        public static IEnumerable<RestApiTableRow> Page(this IEnumerable<RestApiTableRow> rows, int? skip, int? take,
            IEnumerable<RestApiTableColumn> defaults, IEnumerable<RestApiTableColumn> columns, IRequest request)
        {
            var layout = defaults.ToList();
            var ordered = rows.ToList();
            var column = request?.GetParameter("o")?.Value;
            var index = layout.FindIndex(x => string.Equals(x.Id, column, StringComparison.OrdinalIgnoreCase));

            if (index >= 0)
            {
                var descending = string.Equals(request.GetParameter("d")?.Value, "desc", StringComparison.OrdinalIgnoreCase);
                var keys = ordered.ToDictionary(x => x, x => SortText(x.Cells?.ElementAtOrDefault(index)));
                ordered = descending
                    ? [.. ordered.OrderByDescending(x => keys[x], SortComparer.Instance)]
                    : [.. ordered.OrderBy(x => keys[x], SortComparer.Instance)];
            }

            return ordered
                .Skip(skip ?? 0)
                .Take(take ?? int.MaxValue)
                .Select(row => Arrange(row, layout, columns))
                .ToList();
        }

        /// <summary>
        /// Returns the text a cell shows, without markup.
        /// </summary>
        /// <param name="cell">The cell, or null.</param>
        /// <returns>The plain text.</returns>
        private static string SortText(RestApiTableCell cell)
        {
            var content = cell?.Content?.ToString() ?? string.Empty;

            if (cell?.Html == true || content.Contains('<'))
            {
                content = WebUtility.HtmlDecode(Regex.Replace(content, "<[^>]*>", string.Empty));
            }

            return content.Trim();
        }

        /// <summary>
        /// Compares cell texts: numbers by value, everything else as text ignoring case. An
        /// empty cell sorts first.
        /// </summary>
        private sealed class SortComparer : IComparer<string>
        {
            /// <summary>
            /// The shared instance.
            /// </summary>
            public static readonly SortComparer Instance = new();

            /// <summary>
            /// Compares two cell texts.
            /// </summary>
            /// <param name="x">The first text.</param>
            /// <param name="y">The second text.</param>
            /// <returns>Less than zero, zero or greater than zero.</returns>
            public int Compare(string x, string y)
            {
                if (double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var a) &&
                    double.TryParse(y, NumberStyles.Float, CultureInfo.InvariantCulture, out var b))
                {
                    return a.CompareTo(b);
                }

                return StringComparer.CurrentCultureIgnoreCase.Compare(x ?? string.Empty, y ?? string.Empty);
            }
        }

        /// <summary>
        /// Aligns positional cells with the requested column layout.
        /// </summary>
        /// <param name="row">The row emitted in the default column order.</param>
        /// <param name="defaults">The default column definitions.</param>
        /// <param name="columns">The requested column definitions.</param>
        /// <returns>The row with its cells in the requested order.</returns>
        public static RestApiTableRow Arrange(RestApiTableRow row, IEnumerable<RestApiTableColumn> defaults,
            IEnumerable<RestApiTableColumn> columns)
        {
            var cells = defaults.Zip(row.Cells).ToDictionary(x => x.First.Id, x => x.Second);
            row.Cells = columns.Select(column => cells.TryGetValue(column.Id, out var cell)
                ? cell : new RestApiTableCell()).ToArray();
            return row;
        }

        /// <summary>
        /// Returns the class identifier carried by the request.
        /// </summary>
        /// <param name="request">The overview request.</param>
        /// <returns>The class identifier, or an empty identifier for an invalid request.</returns>
        public static Guid GetClassId(IRequest request)
        {
            return Guid.TryParse(request?.GetParameter<ClassIdParameter>()?.Value, out var id)
                ? id : Guid.Empty;
        }

        /// <summary>
        /// Resolves the selected class and its base classes without following composition parents.
        /// </summary>
        /// <param name="classId">The selected class identifier.</param>
        /// <param name="resolve">The function used to load each class.</param>
        /// <returns>The defining classes, indexed by identifier.</returns>
        public static IReadOnlyDictionary<Guid, Class> Resolve(Guid classId, Func<Guid, Class> resolve)
        {
            var classes = new Dictionary<Guid, Class>();
            var current = classId;

            while (current != Guid.Empty && !classes.ContainsKey(current))
            {
                var item = resolve(current);
                if (item is null)
                {
                    break;
                }

                classes.Add(current, item);
                current = item.InheritedId ?? Guid.Empty;
            }

            return classes;
        }
    }
}
