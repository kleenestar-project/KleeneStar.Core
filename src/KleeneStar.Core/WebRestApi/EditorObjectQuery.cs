using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDashboard.Widgets;
using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// What an object add-on of the editor asks for (<c>Assets/js/editor/addons/*.js</c>): a filter
    /// over the objects of the installation, read the way the reader is allowed to read them.
    /// </summary>
    /// <param name="Workspace">The key of the workspace, or blank for every workspace.</param>
    /// <param name="Class">The name of the class, or blank for every class. Compared without case.</param>
    /// <param name="Kind">The object kind (<see cref="ObjectKind"/>), or blank for every kind.</param>
    /// <param name="State">"open", "done" or blank for both - read from the workflow's status category.</param>
    /// <param name="Mine">Only the objects assigned to the reader.</param>
    /// <param name="Wql">An additional WQL condition over the object, or blank.</param>
    /// <param name="Max">The number of objects answered (1 to <see cref="EditorObjectQuery.MaxItems"/>).</param>
    /// <param name="Hierarchy">Whether the objects are arranged below their parents, as the
    /// dashboard widget <c>kleenestar_objects</c> does.</param>
    public sealed record EditorObjectFilter
    (
        string Workspace = null,
        string Class = null,
        string Kind = null,
        string State = null,
        bool Mine = false,
        string Wql = null,
        int Max = 10,
        bool Hierarchy = false
    );

    /// <summary>
    /// One object as an add-on shows it.
    /// </summary>
    /// <param name="Object">The object.</param>
    /// <param name="Category">Its status category, or <see langword="null"/> for a class without a workflow.</param>
    /// <param name="Depth">How far it is indented in a tree, 0 for a root and in a flat list.</param>
    /// <param name="Context">Whether it is a parent the filter did not select, shown so its branch can be read.</param>
    public sealed record EditorObjectItem(Model.Entities.Object Object, StatusCategory Category, int Depth = 0, bool Context = false);

    /// <summary>
    /// The answer to a filter: the objects, how many matched, and whether the scan stopped
    /// before it had looked at everything.
    /// </summary>
    /// <param name="Items">The objects, changed last first, at most the filter's maximum; in a tree
    /// with the parents their branches need beside them.</param>
    /// <param name="Total">How many objects matched within the scan.</param>
    /// <param name="Truncated">Whether the scan ended at <see cref="EditorObjectQuery.ScanLimit"/>, so <paramref name="Total"/> is a lower bound.</param>
    public sealed record EditorObjectResult(IReadOnlyList<EditorObjectItem> Items, int Total, bool Truncated);

    /// <summary>
    /// Runs the filters of the editor's object add-ons.
    /// </summary>
    /// <remarks>
    /// Workspace, class, kind and assignee are columns and narrow the query; the state cannot,
    /// it is a value row of the workflow field, so it is applied to the rows as they are read,
    /// page by page, newest first, bounded by <see cref="ScanLimit"/>, and the WQL condition
    /// with it. The count a figure add-on shows is therefore exact up to that bound and
    /// reported as a lower bound beyond it. A flat list is always ordered by the last change;
    /// a tree is read and ordered like the dashboard widget, whose tree it is.
    /// <para>
    /// Every read goes through <c>ObjectManager</c>, so what a document shows its reader is
    /// narrowed by the reader's permissions and security levels: the same add-on in the same
    /// document lists different objects for different readers, and never one the reader could
    /// not open.
    /// </para>
    /// </remarks>
    public static class EditorObjectQuery
    {
        /// <summary>
        /// The largest number of objects an add-on may ask for.
        /// </summary>
        public const int MaxItems = 50;

        /// <summary>
        /// The largest number of pages the tree below a page shows.
        /// </summary>
        public const int MaxChildren = 200;

        /// <summary>
        /// The most levels the tree below a page shows.
        /// </summary>
        public const int MaxDepth = 6;

        /// <summary>
        /// The number of objects read at most to answer one filter.
        /// </summary>
        public const int ScanLimit = 2000;

        /// <summary>
        /// The number of objects read per page of the scan.
        /// </summary>
        private const int PageSize = 200;

        /// <summary>
        /// Runs a filter for a reader.
        /// </summary>
        /// <param name="filter">The filter.</param>
        /// <param name="identityId">The reader, <see cref="Guid.Empty"/> for nobody.</param>
        /// <returns>The result; an empty one for a workspace or class that does not exist.</returns>
        public static EditorObjectResult Run(EditorObjectFilter filter, Guid identityId)
        {
            filter ??= new EditorObjectFilter();

            var max = Math.Clamp(filter.Max, 1, MaxItems);
            var query = Narrow(filter, identityId);

            if (query is null)
            {
                return new EditorObjectResult([], 0, false);
            }

            var categories = CoreHub.StatusManager
                .GetStatusCategories(new Query<StatusCategory>())
                .ToDictionary(x => x.Id);
            var contexts = new Dictionary<Guid, ObjectBoardClassContext>();

            if (filter.Hierarchy)
            {
                return Tree(filter, identityId, max, contexts, categories);
            }

            // compiled once: a search in all texts is run while its expression is read
            var condition = string.IsNullOrWhiteSpace(filter.Wql) ? null : WqlFilter.Compile<Model.Entities.Object>(filter.Wql.Trim());

            var items = new List<EditorObjectItem>();
            var total = 0;
            var scanned = 0;
            var truncated = false;

            while (true)
            {
                var page = CoreHub.ObjectManager.GetObjects(Narrow(filter, identityId).WithPaging(scanned, PageSize)).ToList();

                scanned += page.Count;

                foreach (var @object in WqlFilter.Apply(condition, page))
                {
                    var category = ResolveCategory(@object, contexts, categories);

                    if (!HasState(category, filter.State))
                    {
                        continue;
                    }

                    total++;

                    if (items.Count < max)
                    {
                        items.Add(new EditorObjectItem(@object, category));
                    }
                }

                if (page.Count < PageSize)
                {
                    break;
                }

                if (scanned >= ScanLimit)
                {
                    truncated = true;

                    break;
                }
            }

            return new EditorObjectResult(items, total, truncated);
        }

        /// <summary>
        /// Runs a filter and arranges what it selects by the hierarchy of the objects. The
        /// objects are read and ordered as the widget <c>kleenestar_objects</c> does it, and the
        /// tree is the widget's own (<see cref="ObjectWidgetTree"/>), so both show the same.
        /// </summary>
        private static EditorObjectResult Tree
        (
            EditorObjectFilter filter,
            Guid identityId,
            int max,
            Dictionary<Guid, ObjectBoardClassContext> contexts,
            IReadOnlyDictionary<Guid, StatusCategory> categories
        )
        {
            var tree = ObjectWidgetTree.Arrange(Select(filter, identityId, contexts, categories, out var truncated));

            return new EditorObjectResult
            (
                [.. tree.Page(0, max).Select(x => new EditorObjectItem(x.Object, ResolveCategory(x.Object, contexts, categories), x.Depth, x.Context))],
                tree.Total,
                truncated
            );
        }

        /// <summary>
        /// Reads every object a filter selects, in the order of its WQL condition, else changed
        /// last first; its maximum is not regarded.
        /// </summary>
        /// <param name="filter">The filter.</param>
        /// <param name="identityId">The reader.</param>
        /// <param name="truncated">Whether there may be more objects than are read.</param>
        /// <returns>The objects.</returns>
        public static IReadOnlyList<Model.Entities.Object> Select(EditorObjectFilter filter, Guid identityId, out bool truncated)
        {
            var categories = CoreHub.StatusManager
                .GetStatusCategories(new Query<StatusCategory>())
                .ToDictionary(x => x.Id);

            return Select(filter, identityId, [], categories, out truncated);
        }

        /// <summary>
        /// Reads every object a filter selects, with what is known about the classes already.
        /// </summary>
        private static IReadOnlyList<Model.Entities.Object> Select
        (
            EditorObjectFilter filter,
            Guid identityId,
            Dictionary<Guid, ObjectBoardClassContext> contexts,
            IReadOnlyDictionary<Guid, StatusCategory> categories,
            out bool truncated
        )
        {
            IQuery<Model.Entities.Object> selection = null;

            truncated = false;

            if (!string.IsNullOrWhiteSpace(filter.Wql))
            {
                var statement = WqlWithin.CreateParser<Model.Entities.Object>().Parse(filter.Wql.Trim());

                if (statement.HasErrors)
                {
                    return [];
                }

                selection = statement.ToQuery(WqlQueryMode.Translatable);
            }

            var query = Narrow(filter, identityId, selection);

            if (query is null)
            {
                return [];
            }

            var read = CoreHub.ObjectManager.GetObjects(query.WithPaging(0, ObjectWidgetTree.ScanLimit)).ToList();

            truncated = read.Count >= ObjectWidgetTree.ScanLimit;

            return [.. read.Where(x => HasState(ResolveCategory(x, contexts, categories), filter.State))];
        }

        /// <summary>
        /// Returns whether an object is in the state a filter asks for.
        /// </summary>
        /// <param name="category">The status category of the object, or <see langword="null"/>.</param>
        /// <param name="state">"open", "done" or anything else for both.</param>
        /// <returns><see langword="true"/> when it is.</returns>
        private static bool HasState(StatusCategory category, string state)
        {
            var done = ObjectBoardProjection.Normalize(category?.Name) == "done";

            return state?.Trim().ToLowerInvariant() switch
            {
                "open" => !done,
                "done" => done,
                _ => true
            };
        }

        /// <summary>
        /// Reads the documents below a document, the ones beside each other by summary.
        /// </summary>
        /// <remarks>
        /// The tree is read level by level, and only below the pages the reader may read, so a
        /// hidden page is left out with everything beneath it. The number of pages is counted
        /// level by level as well: what is cut off is the deepest part of the tree.
        /// </remarks>
        /// <param name="parent">The parent document.</param>
        /// <param name="max">The number of pages answered (1 to <see cref="MaxChildren"/>).</param>
        /// <param name="depth">The number of levels (1 to <see cref="MaxDepth"/>).</param>
        /// <returns>The pages in the order of the tree, and whether some were left out for
        /// their number.</returns>
        public static EditorObjectResult Children(Model.Entities.Object parent, int max, int depth = 1)
        {
            if (parent is null)
            {
                return new EditorObjectResult([], 0, false);
            }

            var left = Math.Clamp(max, 1, MaxChildren);
            var known = new HashSet<Guid> { parent.Id };
            var children = new Dictionary<Guid, List<Model.Entities.Object>>();
            var level = new List<Guid> { parent.Id };
            var truncated = false;

            for (var number = 1; number <= Math.Clamp(depth, 1, MaxDepth) && level.Count > 0 && !truncated; number++)
            {
                var parents = level.Select(x => (Guid?)x).ToList();
                var pages = CoreHub.ObjectManager
                    .GetObjects(new Query<Model.Entities.Object>()
                        .Where(x => parents.Contains(x.ParentId))
                        .Where(x => x.State == WorkspaceState.Active)
                        .OrderByAsc(x => x.Summary)
                        .WithPaging(0, left + 1))
                    .Where(x => known.Add(x.Id))
                    .ToList();

                truncated = pages.Count > left;

                foreach (var page in pages.Take(left))
                {
                    if (!children.TryGetValue(page.ParentId.Value, out var siblings))
                    {
                        children[page.ParentId.Value] = siblings = [];
                    }

                    siblings.Add(page);
                }

                level = [.. pages.Take(left).Select(x => x.Id)];
                left -= level.Count;
            }

            var items = new List<EditorObjectItem>();

            void Walk(Guid id, int number)
            {
                foreach (var page in children.GetValueOrDefault(id) ?? [])
                {
                    items.Add(new EditorObjectItem(page, null, number));
                    Walk(page.Id, number + 1);
                }
            }

            Walk(parent.Id, 0);

            return new EditorObjectResult(items, items.Count, truncated);
        }

        /// <summary>
        /// Checks a WQL condition before it is run, so an author learns why a list stays empty.
        /// </summary>
        /// <param name="wql">The condition.</param>
        /// <param name="error">The parser's reason when it is refused.</param>
        /// <returns><see langword="true"/> for a blank or valid condition.</returns>
        public static bool TryValidate(string wql, out string error)
        {
            return WqlFilter.TryValidate<Model.Entities.Object>(wql, out error);
        }

        /// <summary>
        /// Builds the query over the columns the filter names, changed last first.
        /// </summary>
        /// <param name="filter">The filter.</param>
        /// <param name="identityId">The reader.</param>
        /// <param name="selection">A query to narrow further, whose order is kept where it has one.</param>
        /// <returns>The query, or <see langword="null"/> when a named workspace or class does not exist.</returns>
        private static IQuery<Model.Entities.Object> Narrow(EditorObjectFilter filter, Guid identityId, IQuery<Model.Entities.Object> selection = null)
        {
            var query = (selection ?? new Query<Model.Entities.Object>())
                .Where(x => x.State == WorkspaceState.Active);

            Guid? workspaceId = null;

            if (!string.IsNullOrWhiteSpace(filter.Workspace))
            {
                var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(filter.Workspace.Trim());

                if (workspace is null)
                {
                    return null;
                }

                var id = workspace.Id;
                workspaceId = id;
                query = query.Where(x => x.WorkspaceId == id);
            }

            if (!string.IsNullOrWhiteSpace(filter.Class))
            {
                var name = filter.Class.Trim();
                var classes = CoreHub.ClassManager
                    .GetClasses(new Query<Model.Entities.Class>())
                    .Where(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
                    .Where(x => workspaceId is null || x.WorkspaceId == workspaceId)
                    .Select(x => x.Id)
                    .ToArray();

                if (classes.Length == 0)
                {
                    return null;
                }

                query = query.Where(x => classes.Contains(x.ClassId));
            }

            // not ObjectKind.Normalize: that reads blank as the default kind, and blank here
            // means every kind - as does "any", the value the add-on's choice leads with
            var kind = filter.Kind?.Trim().ToLowerInvariant();

            if (!string.IsNullOrWhiteSpace(kind) && kind != "any")
            {
                query = query.WhereEquals(x => x.Kind, kind);
            }

            if (filter.Mine)
            {
                if (identityId == Guid.Empty)
                {
                    return null;
                }

                query = query.Where(x => x.AssigneeId == identityId);
            }

            return query.OrderBys.Count > 0 ? query : query.OrderByDesc(x => x.Updated);
        }

        /// <summary>
        /// Resolves the status category of an object, building the board context of its class once.
        /// </summary>
        private static StatusCategory ResolveCategory
        (
            Model.Entities.Object @object,
            Dictionary<Guid, ObjectBoardClassContext> contexts,
            IReadOnlyDictionary<Guid, StatusCategory> categories
        )
        {
            if (!contexts.TryGetValue(@object.ClassId, out var context))
            {
                var @class = CoreHub.ClassManager.GetClass(@object.ClassId);
                context = @class is null ? null : ObjectBoardProjection.BuildClassContext(@class);
                contexts[@object.ClassId] = context;
            }

            return ObjectBoardProjection.ResolveCategory(@object.Id, context, categories);
        }
    }
}
