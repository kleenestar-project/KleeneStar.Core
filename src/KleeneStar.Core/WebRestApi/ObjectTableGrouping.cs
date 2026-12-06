using KleeneStar.Core.WebInsight;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.WebMessage;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The columns of an object table a grouping entry of a hierarchy path can group by, and the
    /// value an object holds in one of them.
    /// </summary>
    /// <remarks>
    /// A group gathers objects that share a value, so a column whose values are all different -
    /// the key, the summary, the timestamps - or that holds a document or files makes no group
    /// and is not offered. The value is the cell content of the column; a column that stores an
    /// id (the assignee, the creator) shows the name its choice offers for it.
    /// </remarks>
    internal static class ObjectTableGrouping
    {
        /// <summary>
        /// The system columns whose values are unique per object or are documents.
        /// </summary>
        private static readonly HashSet<string> _excluded = new(StringComparer.OrdinalIgnoreCase)
        {
            "key", "summary", "description", "created", "updated"
        };

        /// <summary>
        /// Returns whether a column can be grouped by.
        /// </summary>
        /// <param name="column">The column.</param>
        /// <returns>True when the column is offered to a grouping.</returns>
        public static bool IsGroupable(ObjectTableColumn column)
        {
            return column is not null
                && column.Read is not null
                && !_excluded.Contains(column.Id)
                && column.FieldType is not FieldType.Attachment;
        }

        /// <summary>
        /// Returns the columns a grouping of a path of a view can group by: those of the table the
        /// path belongs to - the classes of the kind in the workspace the context names, or the
        /// classes of the insight it names.
        /// </summary>
        /// <param name="viewKey">The view the path belongs to.</param>
        /// <param name="contextKey">The workspace key or the insight id.</param>
        /// <param name="request">The request, which localizes the labels.</param>
        /// <returns>The columns as <c>{ id, label }</c>, in the order of the table.</returns>
        public static IReadOnlyList<(string Id, string Label)> Columns(string viewKey, string contextKey, IRequest request)
        {
            return [.. Catalog(viewKey, contextKey, request).Columns
                .Where(IsGroupable)
                .Select(x => (x.Id, x.Label))];
        }

        /// <summary>
        /// Returns what a grouping reads of an object: its value in a column and the label the
        /// table shows for it. The values of the objects are read once, on the first question.
        /// </summary>
        /// <param name="catalog">The columns of the table.</param>
        /// <param name="objects">The objects the tree is built from.</param>
        /// <returns>The reader.</returns>
        public static Func<string, ObjectEntity, (string Value, string Label)> Reader(ObjectTableColumnCatalog catalog, IReadOnlyCollection<ObjectEntity> objects)
        {
            var columns = catalog.Columns
                .Where(IsGroupable)
                .GroupBy(x => x.Id, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);
            var ids = objects.Select(x => x.Id).ToHashSet();
            var projection = new Lazy<ObjectTableProjection>(() => ObjectTableProjection.Build(objects));
            var others = new Dictionary<Guid, ObjectTableProjection>();

            return (field, item) =>
            {
                if (item is null || string.IsNullOrWhiteSpace(field) || !columns.TryGetValue(field, out var column))
                {
                    return (null, null);
                }

                // a linked record outside the table is read on its own, its values with it
                ObjectTableProjection source;

                if (ids.Contains(item.Id))
                {
                    source = projection.Value;
                }
                else if (!others.TryGetValue(item.Id, out source))
                {
                    source = ObjectTableProjection.Build([item]);
                    others[item.Id] = source;
                }

                var value = column.Read(item, source);

                if (string.IsNullOrWhiteSpace(value))
                {
                    return (null, null);
                }

                var label = column.Template?.Items?.FirstOrDefault(x => !string.IsNullOrEmpty(x.Id) && string.Equals(x.Id, value, StringComparison.OrdinalIgnoreCase))?.Text;

                return (value, string.IsNullOrWhiteSpace(label) ? value : label);
            };
        }

        /// <summary>
        /// Builds the column catalog of the table a view and its context stand for.
        /// </summary>
        /// <param name="viewKey">The view.</param>
        /// <param name="contextKey">The workspace key or the insight id.</param>
        /// <param name="request">The request.</param>
        /// <returns>The catalog.</returns>
        private static ObjectTableColumnCatalog Catalog(string viewKey, string contextKey, IRequest request)
        {
            // the columns are those of the workspace or the insight, whichever tab names them
            contextKey = global::KleeneStar.Core.WebHierarchy.HierarchyPathContext.Base(contextKey);

            if (string.Equals(viewKey, InsightScope.QuickfilterView, StringComparison.OrdinalIgnoreCase))
            {
                var insight = Guid.TryParse(contextKey, out var id) ? CoreHub.InsightManager.GetInsight(id) : null;

                return ObjectTableColumnCatalog.Build
                (
                    InsightScope.MayRead(insight, request) ? InsightScope.GetClasses(insight).Select(x => x.Id) : [],
                    request
                );
            }

            var kind = string.Equals(viewKey, global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.KanbanQuickfilter.ViewKey, StringComparison.OrdinalIgnoreCase)
                ? ObjectKind.Asset
                : ObjectKind.Issue;

            return ObjectTableColumnCatalog.Build(CoreHub.WorkspaceManager.GetWorkspaceByKey(contextKey)?.Id, kind, request);
        }
    }
}
