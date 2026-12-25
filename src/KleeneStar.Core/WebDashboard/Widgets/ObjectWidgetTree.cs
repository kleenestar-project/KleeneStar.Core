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
        private const int ScanLimit = 2000;

        /// <summary>
        /// Lists one page of the selected objects as a tree.
        /// </summary>
        /// <param name="context">The board and the settings.</param>
        /// <param name="query">The objects, in the order they are listed.</param>
        /// <param name="emptyKey">The key of the text shown without objects.</param>
        /// <returns>The list, its items carrying their depth.</returns>
        public static DashboardWidgetData Page(DashboardWidgetContext context, IQuery<ObjectEntity> query, string emptyKey)
        {
            var matched = CoreHub.ObjectManager.GetObjects(query.WithPaging(0, ScanLimit)).ToList();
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

            var limit = context.Number("limit", 10, 1, 50);
            var order = rows.Where(x => selected.Contains(x.Object.Id)).Select(x => x.Object).ToList();
            var offset = context.PageOffset(limit, order.Count);
            var page = order.Skip(offset).Take(limit).ToList();
            var visible = page.Select(x => x.Id).ToHashSet();

            foreach (var @object in page)
            {
                for (var id = @object.ParentId; id is Guid parentId && all.TryGetValue(parentId, out var parent) && visible.Add(parentId); id = parent.ParentId)
                {
                }
            }

            var shownRows = rows.Where(x => visible.Contains(x.Object.Id)).ToList();
            var data = ObjectWidgetLists.Of(context, [.. shownRows.Select(x => x.Object)], emptyKey);
            var onPage = page.Select(x => x.Id).ToHashSet();

            for (var index = 0; index < shownRows.Count; index++)
            {
                data.Items[index].Depth = shownRows[index].Depth;
                data.Items[index].Context = !onPage.Contains(shownRows[index].Object.Id);
            }

            data.Paging = DashboardWidgetPaging.Of(offset, limit, order.Count);

            return data;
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
