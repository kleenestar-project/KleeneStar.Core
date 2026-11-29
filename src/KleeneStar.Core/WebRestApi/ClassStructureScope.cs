using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;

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
            var badge = new HtmlElementTextSemanticsSpan(new HtmlText(name))
            {
                Class = "badge rounded-pill text-bg-secondary"
            };

            return new RestApiTableCell { Content = badge.ToString(), Html = true };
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
