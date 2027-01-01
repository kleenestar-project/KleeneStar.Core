using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// A list of objects arranged by their hierarchy: every object below its parent. A parent
    /// the filter did not select stands as context above its children, so the branch can be
    /// read; context rows are not counted and not paged.
    /// </summary>
    internal static class ObjectWidgetTree
    {
        /// <summary>
        /// The most objects one tree is built from.
        /// </summary>
        public const int ScanLimit = 2000;

        /// <summary>
        /// One row of a tree.
        /// </summary>
        /// <param name="Object">The object.</param>
        /// <param name="Depth">How far it is indented, 0 for a root.</param>
        /// <param name="Context">Whether it stands there only so the branch can be read.</param>
        public sealed record Row(ObjectEntity Object, int Depth, bool Context);

        /// <summary>
        /// Selected objects arranged by their hierarchy.
        /// </summary>
        /// <param name="rows">Every row of the tree, in its order.</param>
        /// <param name="all">The objects of the tree, by id.</param>
        /// <param name="selected">The ids of the selected objects.</param>
        public sealed class Arrangement(IReadOnlyList<(ObjectEntity Object, int Depth)> rows, IReadOnlyDictionary<Guid, ObjectEntity> all, IReadOnlySet<Guid> selected)
        {
            private readonly List<ObjectEntity> _order = [.. rows.Where(x => selected.Contains(x.Object.Id)).Select(x => x.Object)];

            /// <summary>
            /// Gets the number of selected objects; the rows for context are not counted.
            /// </summary>
            public int Total => _order.Count;

            /// <summary>
            /// Returns one page of the selected objects and the ancestors their branches need.
            /// </summary>
            /// <param name="offset">The first selected object, counted from 0.</param>
            /// <param name="limit">The number of selected objects.</param>
            /// <returns>The rows, in the order of the tree.</returns>
            public IReadOnlyList<Row> Page(int offset, int limit)
            {
                var page = _order.Skip(offset).Take(limit).Select(x => x.Id).ToHashSet();
                var visible = page.ToHashSet();

                foreach (var @object in page.Select(x => all[x]))
                {
                    for (var id = @object.ParentId; id is Guid parentId && all.TryGetValue(parentId, out var parent) && visible.Add(parentId); id = parent.ParentId)
                    {
                    }
                }

                return [.. rows.Where(x => visible.Contains(x.Object.Id)).Select(x => new Row(x.Object, x.Depth, !page.Contains(x.Object.Id)))];
            }
        }

        /// <summary>
        /// Lists one page of the selected objects as a tree.
        /// </summary>
        /// <param name="context">The board and the settings.</param>
        /// <param name="query">The objects, in the order they are listed.</param>
        /// <param name="emptyKey">The key of the text shown without objects.</param>
        /// <returns>The list, its items carrying their depth.</returns>
        public static DashboardWidgetData Page(DashboardWidgetContext context, IQuery<ObjectEntity> query, string emptyKey)
        {
            var tree = Arrange([.. CoreHub.ObjectManager.GetObjects(query.WithPaging(0, ScanLimit))]);
            var limit = context.Number("limit", 10, 1, 50);
            var offset = context.PageOffset(limit, tree.Total);
            var rows = tree.Page(offset, limit);
            var data = ObjectWidgetLists.Of(context, [.. rows.Select(x => x.Object)], emptyKey);

            for (var index = 0; index < rows.Count; index++)
            {
                data.Items[index].Depth = rows[index].Depth;
                data.Items[index].Context = rows[index].Context;
            }

            data.Paging = DashboardWidgetPaging.Of(offset, limit, tree.Total);

            return data;
        }

        /// <summary>
        /// Arranges objects below their parents.
        /// </summary>
        /// <param name="matched">The selected objects, in the order they are listed.</param>
        /// <returns>The tree.</returns>
        public static Arrangement Arrange(IReadOnlyList<ObjectEntity> matched)
        {
            var all = matched.ToDictionary(x => x.Id);
            var selected = all.Keys.ToHashSet();
            var missing = ParentsNotIn(matched, all);

            // the ancestors, one level per read; what the reader may not open ends the branch
            while (missing.Count > 0)
            {
                var ids = missing;
                var parents = CoreHub.ObjectManager
                    .GetObjects(new Query<ObjectEntity>().Where(x => ids.Contains(x.Id)))
                    .Where(x => all.TryAdd(x.Id, x))
                    .ToList();

                missing = ParentsNotIn(parents, all);
            }

            // siblings stand in the order of the first selected object of their branch
            var children = new Dictionary<Guid, List<ObjectEntity>>();
            var roots = new List<ObjectEntity>();
            var placed = new HashSet<Guid>();

            foreach (var @object in matched)
            {
                for (var current = @object; current is not null && placed.Add(current.Id);)
                {
                    if (current.ParentId is Guid parentId && all.TryGetValue(parentId, out var parent))
                    {
                        if (!children.TryGetValue(parentId, out var list))
                        {
                            children[parentId] = list = [];
                        }

                        list.Add(current);
                        current = parent;
                    }
                    else
                    {
                        roots.Add(current);
                        current = null;
                    }
                }
            }

            var rows = new List<(ObjectEntity Object, int Depth)>();

            void Walk(ObjectEntity @object, int depth)
            {
                // an archived ancestor is left out, its children move up
                var shown = @object.State == WorkspaceState.Active;

                if (shown)
                {
                    rows.Add((@object, depth));
                }

                foreach (var child in children.GetValueOrDefault(@object.Id) ?? [])
                {
                    Walk(child, shown ? depth + 1 : depth);
                }
            }

            roots.ForEach(x => Walk(x, 0));

            return new Arrangement(rows, all, selected);
        }

        /// <summary>
        /// Returns the ids of the parents that are not read yet.
        /// </summary>
        /// <param name="objects">The objects whose parents are asked for.</param>
        /// <param name="known">The objects already read.</param>
        /// <returns>The ids.</returns>
        private static List<Guid> ParentsNotIn(IEnumerable<ObjectEntity> objects, IReadOnlyDictionary<Guid, ObjectEntity> known)
        {
            return [.. objects
                .Where(x => x.ParentId is Guid id && !known.ContainsKey(id))
                .Select(x => x.ParentId.Value)
                .Distinct()];
        }
    }
}
