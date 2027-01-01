using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Core.WebHierarchy;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebReport;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebCore.WebStatusPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;

// The entity type Object collides with System.Object; alias it so the signatures read
// naturally.
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Project-wide base for the table endpoint of a kind's overview: the workspace's
    /// objects of the <see cref="Kind"/>, filtered by the search term and the personal
    /// quickfilters (favorites, assigned to me, created by me, archived, pending approvals),
    /// sorted, and paged.
    /// </summary>
    /// <remarks>
    /// The columns are not fixed. Every field of every class of the kind in the workspace is
    /// offered as a column alongside the object's own properties (see
    /// <see cref="ObjectTableColumnCatalog"/>), and which of them a table shows, in what
    /// order and at what width, is the choice of the user looking at it. That choice is
    /// stored per identity in the <c>UserSession</c> table through
    /// <see cref="WebManager.ISessionManager"/>, and it is stored per view: an overview
    /// hosts several tabs backed by one endpoint, and the <c>v</c> parameter in the address
    /// of each tab's table tells them apart, so two tabs of the same workspace keep separate
    /// column sets.
    ///
    /// Being a favorite is deliberately not a column: it is a mark on the row, so a favorite object
    /// shows a favorite mark beside its key and is toggled from the row menu.
    ///
    /// The endpoint is a plain <see cref="IRestApi"/> rather than a
    /// <c>RestApiTable&lt;Object&gt;</c> because the favorite scope is a per-identity
    /// projection (the favorite flag lives on the caller's visit rows) that a WebIndex query
    /// cannot express — the base class would page the wrong set. Filtering, sorting and
    /// paging therefore run in memory over the workspace's objects. The endpoint honours the
    /// same query parameters the other REST tables use: <c>q</c> (substring search), <c>wql</c>
    /// (an expression of the advanced search, which takes the place of <c>q</c>), <c>f</c>
    /// (comma-separated quickfilter ids), <c>p</c> (zero-based page number), <c>l</c> (page
    /// size), <c>o</c> (order column id) and <c>d</c> (order direction). <c>export</c>
    /// (<c>csv</c> or <c>xlsx</c>) answers every row of the same query as a file instead of a
    /// page (<see cref="TableExport"/>).
    ///
    /// A concrete subclass fixes the kind it lists and the view its user-defined
    /// quickfilters are stored under; each concrete endpoint registers at its own route, so
    /// this base must stay abstract. It exists because the issue and asset tables were
    /// written twice and drifted: the asset one never gained the column catalog, which is
    /// the whole point of the view.
    /// </remarks>
    public abstract class RestApiObjectKindTable : IRestApi
    {
        /// <summary>
        /// The expressions of the advanced search, kept as long as their request, which narrows
        /// by them first and orders by them afterwards.
        /// </summary>
        private static readonly ConditionalWeakTable<IRequest, WqlReading<ObjectEntity>> _readings = new();

        /// <summary>
        /// The default page size used when the request carries no (or an invalid)
        /// <c>l</c> parameter.
        /// </summary>
        private const int DefaultPageSize = 50;

        /// <summary>
        /// The request parameter naming the view whose column layout applies.
        /// </summary>
        private const string ViewParameter = "v";

        /// <summary>The quickfilter id prefix shared by every chip.</summary>
        private const string IdPrefix = "qf_";

        /// <summary>Quickfilter id of the favorite chip.</summary>
        protected const string FavoritesId = IdPrefix + "favorites";

        /// <summary>Quickfilter id of the assigned-to-me chip.</summary>
        protected const string MineId = IdPrefix + "mine";

        /// <summary>Quickfilter id of the created-by-me chip.</summary>
        protected const string CreatedId = IdPrefix + "created";

        /// <summary>Quickfilter id of the archived chip.</summary>
        protected const string ArchivedId = IdPrefix + "archived";

        /// <summary>
        /// Gets the persisted kind key the table is scoped to.
        /// </summary>
        protected abstract string Kind { get; }

        /// <summary>
        /// Gets the key the quickfilters a user defined for this view are stored under. The
        /// bar and the table have to agree on it.
        /// </summary>
        protected abstract string ViewKey { get; }

        /// <summary>
        /// Builds the row overflow menu. The default is empty, because the routes such a
        /// menu addresses (edit, copy, delete, favorite) exist per kind and a kind without
        /// them must not offer entries that lead nowhere.
        /// </summary>
        /// <param name="entity">The object the options act on.</param>
        /// <param name="favorite">Whether the calling identity has marked the object as a favorite.</param>
        /// <param name="request">The request used to resolve localized labels and URIs.</param>
        /// <returns>The overflow menu options.</returns>
        protected virtual IEnumerable<RestApiOption> GetOptions(ObjectEntity entity, bool favorite, IRequest request)
        {
            return [];
        }

        /// <summary>
        /// Builds the filtered, sorted, paged page of the workspace's objects and returns it
        /// as a table result response.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The table result as a JSON response.</returns>
        [Method(RequestMethod.GET)]
        public virtual IResponse Get(IRequest request)
        {
            // the quickbar asks what the table can arrange by before it asks for rows
            if (request?.GetParameter("arrange") is not null)
            {
                return HierarchyPathSupport.Arrange(ViewKey, PathContext(request), request);
            }

            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            var pageNumber = Math.Max(0, ParseInt(request, "p", 0));
            var pageSize = ParseInt(request, "l", DefaultPageSize);
            if (pageSize <= 0)
            {
                pageSize = DefaultPageSize;
            }

            var filters = request?.GetParameter("f")?.Value?
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
            var selected = new HashSet<string>(filters, StringComparer.OrdinalIgnoreCase);

            var favoriteIds = CoreHub.ObjectManager.GetFavoriteObjects(ownerId)
                .Select(x => x.Id)
                .ToHashSet();

            var objects = RetrieveScope(request).AsEnumerable();

            // the archived chip flips the lifecycle scope: without it the table shows the
            // active objects, with it the archived history
            var state = selected.Contains(ArchivedId)
                ? Model.Entities.WorkspaceState.Archived
                : Model.Entities.WorkspaceState.Active;
            var population = objects.Where(x => x.State == state).ToList();
            objects = population;

            if (selected.Contains(FavoritesId))
            {
                objects = objects.Where(x => favoriteIds.Contains(x.Id));
            }

            if (selected.Contains(MineId))
            {
                objects = objects.Where(x => x.AssigneeId == ownerId);
            }

            if (selected.Contains(CreatedId))
            {
                objects = objects.Where(x => x.CreatorId == ownerId);
            }

            if (selected.Contains(ObjectKindQuickfilter.PendingApprovalId))
            {
                var pending = CoreHub.ApprovalManager.GetObjectIds(global::KleeneStar.Core.WebApproval.ApprovalCondition.Pending);

                objects = objects.Where(x => pending.Contains(x.Id));
            }

            objects = Search(objects, request);

            // the filters the user defined are resolved from storage rather than from a chip
            // id handled above, and narrow further so they combine with the scopes and the
            // search
            // the filters are those of the tab the request names (v), every tab keeping its own
            objects = CustomQuickfilterSupport.Apply(filters, objects, CustomQuickfilterSupport.TabViewKey(ViewKey, request));

            var catalog = BuildCatalog(request);
            var layout = ResolveLayout(catalog, request);

            var filtered = objects.ToList();

            // the hierarchy path the quickbar chose builds the tree; without one the table is the
            // flat list. paging counts roots, because a page that split a parent from its
            // children would show orphans
            var roots = Arrange(filtered, population, catalog, layout, request);

            // an export writes every row the table shows across all pages, in its order and
            // with its visible columns
            if (TableExport.FormatOf(request) is { } format)
            {
                return Export(format, roots, layout, request);
            }

            var page = roots
                .Skip(pageNumber * pageSize)
                .Take(pageSize)
                .ToList();

            // the values and class definitions of the whole page are read in one go, so a
            // table with twenty field columns does not issue a query per cell. the nested rows
            // are part of the page, so their values are read with it
            var projection = ObjectTableProjection.Build([.. Flatten(page)]);

            var result = new RestApiTableResult()
            {
                Title = null,
                Columns = layout.Select(x => x.Column.ToRestApiColumn(x.Visible, x.Width)),
                Rows = page.Select(x => BuildRow(x, layout, projection, favoriteIds, request)),
                Pagination = new RestApiPaginationInfo()
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalCount = roots.Count
                }
            };

            return result.ToResponse();
        }

        /// <summary>
        /// Answers the rows of the table as a file (<c>export=csv</c> or <c>export=xlsx</c>):
        /// the records the filters matched, across every page, in the order the table shows
        /// them, with the columns the user has shown, in their order.
        /// </summary>
        /// <remarks>
        /// The rows are those of the table, so an export never holds more than the screen:
        /// the scope, the chips, the search and the hierarchy path narrow it alike. A hierarchy
        /// path flattens into its records; the rows of folders, groups and classes, and the
        /// rows shown only as context or as a link, are no results and are left out.
        /// </remarks>
        /// <param name="format">The format, <see cref="TableExport.Csv"/> or <see cref="TableExport.Xlsx"/>.</param>
        /// <param name="roots">The root rows, ordered.</param>
        /// <param name="layout">The effective columns.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The download.</returns>
        private IResponse Export(string format, IReadOnlyList<HierarchyNode> roots, IReadOnlyList<ObjectTableColumnState> layout, IRequest request)
        {
            var objects = Records(roots).Take(TableExport.MaxRows).ToList();
            var columns = layout.Where(x => x.Visible).Select(x => x.Column).ToList();

            if (columns.Count == 0)
            {
                columns = [.. layout.Select(x => x.Column)];
            }

            var projection = ObjectTableProjection.Build(objects);
            var rows = objects.Select(o => (IReadOnlyList<object>)[.. columns.Select(c => c.ReadExport(o, projection))]);

            return TableExport.ToResponse(format, ExportName(request), [.. columns.Select(x => x.Label)], rows, request);
        }

        /// <summary>
        /// Returns the name of an export file, without extension: the workspace key and the
        /// kind (<c>DEV-issue</c>).
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The file name.</returns>
        protected virtual string ExportName(IRequest request)
        {
            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;

            return string.IsNullOrWhiteSpace(workspaceKey) ? Kind : $"{workspaceKey}-{Kind}";
        }

        /// <summary>
        /// Walks the rows of the table in the order they are drawn and returns the records
        /// among them, each once: no structure rows, and no rows shown only as context or as a
        /// link.
        /// </summary>
        /// <param name="roots">The root rows, ordered.</param>
        /// <returns>The records, in table order.</returns>
        private static IEnumerable<ObjectEntity> Records(IEnumerable<HierarchyNode> roots)
        {
            var seen = new HashSet<Guid>();
            var pending = new Stack<HierarchyNode>(roots.Reverse());

            while (pending.Count > 0)
            {
                var current = pending.Pop();

                if (current.IsObject && !current.IsContext && !current.IsLink && seen.Add(current.Id))
                {
                    yield return current.Object;
                }

                for (var i = current.Children.Count - 1; i >= 0; i--)
                {
                    pending.Push(current.Children[i]);
                }
            }
        }

        /// <summary>
        /// Arranges the matches of the table as the hierarchy path of the request (<c>h</c>)
        /// describes, or as the flat list when it names none.
        /// </summary>
        /// <param name="matches">The objects that pass the table's filters.</param>
        /// <param name="population">The objects of the lifecycle scope, which a path may show as context.</param>
        /// <param name="catalog">The columns of the table, which a grouping of the path groups by.</param>
        /// <param name="layout">The effective columns, which order the rows.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The root rows, ordered.</returns>
        private IReadOnlyList<HierarchyNode> Arrange
        (
            IReadOnlyList<ObjectEntity> matches,
            IReadOnlyList<ObjectEntity> population,
            ObjectTableColumnCatalog catalog,
            IReadOnlyList<ObjectTableColumnState> layout,
            IRequest request
        )
        {
            var definition = HierarchyPathSupport.Resolve(request?.GetParameter("h")?.Value, ViewKey, request);

            if (definition is not null)
            {
                var context = HierarchyBuildContext.Create
                (
                    RetrieveClasses(population, request),
                    population,
                    ObjectTableGrouping.Reader(catalog, population)
                );
                var built = HierarchyPathBuilder.Build(definition, context, matches, x => Sort(x, layout, request));

                if (built is not null)
                {
                    return built.Roots;
                }
            }

            return [.. Sort(matches, layout, request).Select(x => HierarchyNode.Of(x))];
        }

        /// <summary>
        /// Returns the context the hierarchy paths a user defines for this table are stored
        /// under besides its view: the workspace key by default, narrowed by the tab the chip
        /// names (<see cref="HierarchyPathContext"/>), so every tab offers paths of its own.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The context key, or null.</returns>
        protected virtual string PathContext(IRequest request)
        {
            return HierarchyPathContext.Of
            (
                request?.GetParameter<WorkspaceKeyParameter>()?.Value,
                request?.GetParameter(HierarchyPathContext.Parameter)?.Value
            );
        }

        /// <summary>
        /// Returns the classes a hierarchy path may show as rows: the classes of the
        /// <see cref="Kind"/> in the workspace and those of the listed objects, with the classes
        /// they are filed in and derive from, so the structure above them is complete.
        /// </summary>
        /// <param name="population">The objects of the table.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The classes.</returns>
        protected virtual IReadOnlyList<Model.Entities.Class> RetrieveClasses(IReadOnlyList<ObjectEntity> population, IRequest request)
        {
            return HierarchyPresentation.Classes(ResolveWorkspace(request)?.Id, Kind, population);
        }

        /// <summary>
        /// Handles the column layout the user configured in the table's column manager: the
        /// visible set, their order and their widths, stored against the calling identity
        /// and the addressed view.
        /// </summary>
        /// <remarks>
        /// The client sends the same payload it sends to <c>RestApiTable.Configure</c>
        /// (<c>{ "c": [{ "id", "visible", "width" }, …] }</c>) plus, on a row reorder, a row
        /// id list under <c>r</c>. This table sorts by a column rather than by a stored row
        /// sequence, so the row list is accepted and ignored.
        /// </remarks>
        /// <param name="request">The incoming request.</param>
        /// <returns><c>204</c> once stored, or <c>400</c> for an unreadable payload.</returns>
        [Method(RequestMethod.PUT)]
        public virtual IResponse Configure(IRequest request)
        {
            var payload = ReadConfigurePayload(request);

            if (payload?.Columns is not { Count: > 0 })
            {
                return new ResponseBadRequest(new StatusMessage("Missing column configuration."));
            }

            var catalog = BuildCatalog(request);
            var known = catalog.Columns.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var snapshot = new List<RestApiTableColumn>(known.Count);

            // the client reports the columns it currently holds; an id it does not know
            // (a field deleted meanwhile, or a stale layout) is dropped rather than stored
            foreach (var update in payload.Columns)
            {
                if (string.IsNullOrWhiteSpace(update?.Id) ||
                    !known.TryGetValue(update.Id, out var column) ||
                    !seen.Add(column.Id))
                {
                    continue;
                }

                snapshot.Add(column.ToRestApiColumn(update.Visible ?? column.DefaultVisible, update.Width));
            }

            if (snapshot.Count == 0)
            {
                return new ResponseBadRequest(new StatusMessage("No known column in the configuration."));
            }

            CoreHub.SessionManager.SetTableLayout(request, ResolveLayoutKey(request), snapshot);

            return new ResponseNoContent();
        }

        /// <summary>
        /// Returns the key the calling identity's column layout for the addressed view is
        /// stored under. The view is named by the <c>v</c> parameter; a table addressed
        /// without one (a direct call, or a tab whose view could not be resolved) falls back
        /// to a shared default, so it still remembers a layout rather than none.
        /// </summary>
        /// <remarks>
        /// The key is namespaced by the concrete endpoint type, not by this base, so the
        /// tables of two kinds never share a stored layout — their column catalogs are
        /// different sets.
        /// </remarks>
        /// <param name="request">The incoming request.</param>
        /// <returns>The layout key.</returns>
        private string ResolveLayoutKey(IRequest request)
        {
            var scope = LayoutScope(request) ?? string.Empty;
            var view = request?.GetParameter(ViewParameter)?.Value;

            if (string.IsNullOrWhiteSpace(view) || view == "null")
            {
                view = "default";
            }

            return $"{GetType().FullName}:{scope}:{view}";
        }

        /// <summary>
        /// Lays the stored per-identity, per-view layout over the catalog: the stored columns
        /// come first in their stored order with their stored visibility and width, and every
        /// column the layout does not mention follows, hidden — a field added to a class
        /// after the user configured the table is offered in the column manager without
        /// forcing itself into the table.
        /// </summary>
        /// <param name="catalog">The columns the table can offer.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The effective columns in display order.</returns>
        private IReadOnlyList<ObjectTableColumnState> ResolveLayout(ObjectTableColumnCatalog catalog, IRequest request)
        {
            var stored = CoreHub.SessionManager.GetTableLayout(request, ResolveLayoutKey(request));

            if (stored is null || stored.Count == 0)
            {
                return
                [
                    .. catalog.Columns.Select(x => new ObjectTableColumnState
                    {
                        Column = x,
                        Visible = x.DefaultVisible
                    })
                ];
            }

            var known = catalog.Columns.ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var layout = new List<ObjectTableColumnState>(known.Count);

            foreach (var entry in stored)
            {
                if (string.IsNullOrWhiteSpace(entry?.Id) ||
                    !known.TryGetValue(entry.Id, out var column) ||
                    !seen.Add(column.Id))
                {
                    continue;
                }

                layout.Add(new ObjectTableColumnState
                {
                    Column = column,
                    Visible = entry.Visible ?? column.DefaultVisible,
                    Width = entry.Width
                });
            }

            layout.AddRange(catalog.Columns
                .Where(x => !seen.Contains(x.Id))
                .Select(x => new ObjectTableColumnState
                {
                    Column = x,
                    Visible = false
                }));

            return layout;
        }

        /// <summary>
        /// Narrows the objects by the search the request carries: an expression of the
        /// advanced search (<c>wql</c>), which replaces the plain search as on every table of
        /// the framework, or else the plain search (<c>q</c>) over key, summary and description.
        /// </summary>
        /// <param name="objects">The objects to narrow.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The narrowed objects; the objects themselves without a search.</returns>
        public static IEnumerable<ObjectEntity> Search(IEnumerable<ObjectEntity> objects, IRequest request)
        {
            var wql = request?.GetParameter("wql")?.Value;

            if (!string.IsNullOrWhiteSpace(wql))
            {
                return FilterWql(wql, objects, request);
            }

            var search = request?.GetParameter("q")?.Value;

            if (string.IsNullOrWhiteSpace(search) || search == "null")
            {
                return objects;
            }

            return objects.Where(x =>
                (x.Key ?? string.Empty).Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (x.Summary ?? string.Empty).Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (x.Description ?? string.Empty).Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Narrows the objects by an expression of the advanced search and records it in the
        /// caller's query history, under the subject the overview's WQL prompt reads back
        /// (the queried type, see <see cref="KleeneStarRestApiWqlPrompt{TIndexItem}"/>).
        /// </summary>
        /// <remarks>
        /// The objects are already in memory - the scope, the favorite and lifecycle chips are
        /// applied there - so the condition is evaluated exactly, the way the index reads it.
        /// Only the condition is taken, and the order by relevance where no column is chosen
        /// (<see cref="Sort"/>): the table sorts and pages by its own parameters. An
        /// expression that does not parse narrows nothing and is not recorded, as on the
        /// framework's tables.
        /// </remarks>
        /// <param name="wql">The expression.</param>
        /// <param name="objects">The objects to narrow.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The narrowed objects.</returns>
        private static IEnumerable<ObjectEntity> FilterWql(string wql, IEnumerable<ObjectEntity> objects, IRequest request)
        {
            var predicate = ReadWql(request)?.Condition;

            if (predicate is null)
            {
                return objects;
            }

            CoreHub.WqlHistoryManager.Record(request, typeof(ObjectEntity).FullName, wql);

            return WqlFilter.Apply(predicate, objects);
        }

        /// <summary>
        /// Reads the expression of the advanced search a request carries, once per request.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The expression, or <see langword="null"/> without one.</returns>
        private static WqlReading<ObjectEntity> ReadWql(IRequest request)
        {
            var wql = request?.GetParameter("wql")?.Value;

            return string.IsNullOrWhiteSpace(wql) ? null : _readings.GetValue(request, _ => WqlFilter.Read<ObjectEntity>(wql));
        }

        /// <summary>
        /// Orders the objects of a table no column is chosen in: by relevance where the advanced
        /// search is ordered by it, else changed last first.
        /// </summary>
        /// <param name="objects">The filtered objects.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The ordered objects.</returns>
        public static IEnumerable<ObjectEntity> Order(IEnumerable<ObjectEntity> objects, IRequest request)
        {
            return ReadWql(request) is { IsRanked: true } reading
                ? reading.Rank(objects)
                : objects.OrderByDescending(x => x.Updated);
        }

        /// <summary>
        /// Orders the objects by the column the client asked for, falling back to the relevance
        /// where the advanced search is ordered by it, else to the most recently updated first.
        /// The comparison runs over the cell content of the column, so a table sorts by what it
        /// shows.
        /// </summary>
        /// <param name="objects">The filtered objects.</param>
        /// <param name="layout">The effective columns.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The ordered objects.</returns>
        private static IEnumerable<ObjectEntity> Sort
        (
            IReadOnlyList<ObjectEntity> objects,
            IReadOnlyList<ObjectTableColumnState> layout,
            IRequest request
        )
        {
            var orderBy = request?.GetParameter("o")?.Value;
            var descending = string.Equals(request?.GetParameter("d")?.Value, "desc", StringComparison.OrdinalIgnoreCase);

            var column = string.IsNullOrWhiteSpace(orderBy)
                ? null
                : layout.FirstOrDefault(x => string.Equals(x.Column.Id, orderBy, StringComparison.OrdinalIgnoreCase))?.Column;

            if (column is null)
            {
                return Order(objects, request);
            }

            // sorting reads the cell content, so the values of every object in scope are
            // needed rather than only those of the page
            var projection = ObjectTableProjection.Build(objects);

            return descending
                ? objects.OrderByDescending(x => column.Read(x, projection), StringComparer.OrdinalIgnoreCase)
                : objects.OrderBy(x => column.Read(x, projection), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Fetches the objects the table lists, in every state - the archived chip decides which
        /// state is shown. The default is the objects of the <see cref="Kind"/> in the workspace
        /// the route names - of one class and its descendants when the address names a class
        /// (<see cref="ObjectClassFilter"/>); an insight's table overrides it with the objects
        /// its query selects.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The objects. The list may be empty.</returns>
        protected virtual IReadOnlyList<ObjectEntity> RetrieveScope(IRequest request)
        {
            var workspace = ResolveWorkspace(request);

            if (workspace is null)
            {
                return [];
            }

            var query = new Query<ObjectEntity>()
                .WhereEquals(x => x.WorkspaceId, workspace.Id)
                .WhereEquals(x => x.Kind, Kind);

            return [.. CoreHub.ObjectManager.GetObjects(ObjectClassFilter.Apply(query, request))];
        }

        /// <summary>
        /// Builds the columns the table can offer. The default offers the fields of the classes
        /// of the <see cref="Kind"/> in the workspace the route names, and of the named class
        /// and its descendants alone when the address names a class.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The column catalog.</returns>
        private protected virtual ObjectTableColumnCatalog BuildCatalog(IRequest request)
        {
            var lineage = ObjectClassFilter.ResolveLineage(request);

            return lineage is not null
                ? ObjectTableColumnCatalog.Build(lineage, request)
                : ObjectTableColumnCatalog.Build(ResolveWorkspace(request)?.Id, Kind, request);
        }

        /// <summary>
        /// Returns what the stored column layouts of the table are kept apart by besides the
        /// view - the workspace key by default, so two workspaces' tables of the same view name
        /// never share a layout. A table narrowed to a class keeps a layout per class, because
        /// it offers the columns of that class rather than those of the whole kind.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The scope part of the layout key.</returns>
        protected virtual string LayoutScope(IRequest request)
        {
            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;
            var classId = ObjectClassFilter.Resolve(request)?.Id;

            return classId is null ? workspaceKey : $"{workspaceKey}@class:{classId}";
        }

        /// <summary>
        /// Resolves the workspace the route names.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The workspace, or <see langword="null"/>.</returns>
        private static Model.Entities.Workspace ResolveWorkspace(IRequest request)
        {
            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;

            return CoreHub.WorkspaceManager.GetWorkspaceByKey(workspaceKey);
        }

        /// <summary>
        /// Walks a set of rows and everything nested beneath them, so the values of a page
        /// can be read in one go rather than per level.
        /// </summary>
        /// <param name="roots">The rows the page starts from.</param>
        /// <returns>The objects of the rows, each once.</returns>
        private static IEnumerable<ObjectEntity> Flatten(IEnumerable<HierarchyNode> roots)
        {
            var seen = new HashSet<Guid>();
            var pending = new Stack<HierarchyNode>(roots);

            while (pending.Count > 0)
            {
                var current = pending.Pop();

                if (current.IsObject && seen.Add(current.Id))
                {
                    yield return current.Object;
                }

                foreach (var child in current.Children)
                {
                    pending.Push(child);
                }
            }
        }

        /// <summary>
        /// Projects a row of the tree to a table row, with the rows nested beneath it.
        /// </summary>
        /// <param name="node">The row.</param>
        /// <param name="layout">The effective columns.</param>
        /// <param name="projection">The loaded class definitions and field values.</param>
        /// <param name="favoriteIds">The objects the calling identity has marked as favorites.</param>
        /// <param name="request">The request used to resolve localized content and URIs.</param>
        /// <returns>The table row.</returns>
        private RestApiTableRow BuildRow
        (
            HierarchyNode node,
            IReadOnlyList<ObjectTableColumnState> layout,
            ObjectTableProjection projection,
            IReadOnlySet<Guid> favoriteIds,
            IRequest request
        )
        {
            var row = node.IsClass
                ? BuildClassRow(node.Class, layout)
                : node.IsGroup
                    ? BuildGroupRow(node, layout, request)
                    : node.IsFolder
                        ? BuildStructureRow($"folder:{node.Folder.Id}", "kleenestar-hierarchy-folder", node.Folder.Name, new IconFolder().Class, layout)
                        : BuildObjectRow(node.Object, layout, projection, favoriteIds, request);

            // the builder orders every level, so the rows below keep its order
            row.Children = node.Children.Count == 0
                ? null
                : [.. node.Children.Select(x => BuildRow(x, layout, projection, favoriteIds, request))];
            row.Context = node.IsContext;

            return row;
        }

        /// <summary>
        /// The cell template of the rows of folders, groups and classes
        /// (<c>kleenestar.core.table.structure.js</c>). A cell's own template takes precedence over
        /// its column's, so a structure row, no record, never shows the inline editor of a
        /// column; <c>kleenestar.css</c> lets its first cell span the row.
        /// </summary>
        public const string StructureCellType = "kleenestar-structure";

        /// <summary>
        /// Projects a class to a table row: its name in the first visible column and the class
        /// icon. A class row is structure, not a record of the table, so it offers no menu, no
        /// link and no inline edit.
        /// </summary>
        /// <param name="class">The class.</param>
        /// <param name="layout">The effective columns.</param>
        /// <returns>The table row.</returns>
        private static RestApiTableRow BuildClassRow(Model.Entities.Class @class, IReadOnlyList<ObjectTableColumnState> layout)
        {
            var first = layout.FirstOrDefault(x => x.Visible) ?? layout.FirstOrDefault();

            return new RestApiTableRow()
            {
                // the prefix keeps a class apart from an object that happens to share its id
                Id = $"class:{@class.Id}",
                Class = "kleenestar-hierarchy-class",
                Cells = [.. layout.Select(x => new RestApiTableCell()
                {
                    Content = ReferenceEquals(x, first) ? @class.Name : null,
                    Type = StructureCellType
                })],
                Options = [],
                Image = @class.Icon?.Uri?.ToString()
            };
        }

        /// <summary>
        /// Projects a group to a table row: the column it groups by, the value its objects share
        /// and their number in the first visible column (<c>Status: Open (3)</c>), so nested
        /// groups of different columns are told apart. A group row is structure like a class row, so it offers no menu,
        /// no link and no inline edit.
        /// </summary>
        /// <param name="node">The group row.</param>
        /// <param name="layout">The effective columns.</param>
        /// <param name="request">The request used to resolve localized content.</param>
        /// <returns>The table row.</returns>
        private static RestApiTableRow BuildGroupRow(HierarchyNode node, IReadOnlyList<ObjectTableColumnState> layout, IRequest request)
        {
            // the column as the table heads it; one the layout does not hold is named by its id
            var column = layout.FirstOrDefault(x => string.Equals(x.Column.Id, node.Group.Field, StringComparison.OrdinalIgnoreCase))?.Column.Label;

            // the prefix keeps a group apart from the records of the table
            return BuildStructureRow($"group:{node.Group.Id}", "kleenestar-hierarchy-group", HierarchyPresentation.GroupText(node, column, request), new IconLayers().Class, layout);
        }

        /// <summary>
        /// Projects a row of structure - a group, a folder of the path - to a table row: its text
        /// in the first visible column and an icon, without menu, link or inline edit.
        /// </summary>
        /// <param name="id">The row id, prefixed by its kind.</param>
        /// <param name="css">The class marking the kind of row.</param>
        /// <param name="text">The text.</param>
        /// <param name="icon">The icon class.</param>
        /// <param name="layout">The effective columns.</param>
        /// <returns>The table row.</returns>
        private static RestApiTableRow BuildStructureRow(string id, string css, string text, string icon, IReadOnlyList<ObjectTableColumnState> layout)
        {
            var first = layout.FirstOrDefault(x => x.Visible) ?? layout.FirstOrDefault();

            return new RestApiTableRow()
            {
                Id = id,
                Class = css,
                Cells = [.. layout.Select(x => new RestApiTableCell()
                {
                    Content = ReferenceEquals(x, first) ? text : null,
                    Type = StructureCellType
                })],
                Options = [],
                Icon = icon
            };
        }

        /// <summary>
        /// Projects a single object to a table row: one cell per column of the effective
        /// layout — including the hidden ones, because the client keeps their content and
        /// shows it the moment the column is switched on — the object endpoint an inline edit
        /// writes through, the link to the detail page and the row menu.
        /// </summary>
        /// <param name="entity">The object to project.</param>
        /// <param name="layout">The effective columns.</param>
        /// <param name="projection">The loaded class definitions and field values.</param>
        /// <param name="favoriteIds">The objects the calling identity has marked as favorites.</param>
        /// <param name="request">The request used to resolve localized content and URIs.</param>
        /// <returns>The table row.</returns>
        private RestApiTableRow BuildObjectRow
        (
            ObjectEntity entity,
            IReadOnlyList<ObjectTableColumnState> layout,
            ObjectTableProjection projection,
            IReadOnlySet<Guid> favoriteIds,
            IRequest request
        )
        {
            // the reading view is addressed through the kind catalog rather than through a
            // route named here, so a kind brings its own detail page without this base
            // knowing it
            var uri = CoreHub.ObjectKindManager.ResolveDetailUri(entity.Kind ?? Kind, entity.Key);
            var favorite = favoriteIds.Contains(entity.Id);

            return new RestApiTableRow()
            {
                Id = entity.Id.ToString(),
                Cells = [.. layout.Select(x => new RestApiTableCell()
                {
                    Content = x.Column.Read?.Invoke(entity, projection)
                })],
                Options = GetOptions(entity, favorite, request).Select(o => o.ToJson()),
                Bind = BuildRowBinding(entity, layout, projection),
                Uri = uri?.ToString(),
                RestApi = ResolveObjectRestUri(entity, request)?.ToString(),
                // a favorite object is marked rather than given a column of its own; the favorite mark
                // sits beside the object icon in the row's leading cell
                Icon = favorite ? "fas fa-star" : null,
                Image = ObjectIcon.Uri(entity)
            };
        }

        /// <summary>
        /// Names the columns this row cannot be edited in, so the cell renderer offers no
        /// editor there.
        /// </summary>
        /// <remarks>
        /// A field column folds the same-named fields of every class of the kind in the
        /// workspace, but a class-specific field exists on one class only. An object of
        /// another class has nowhere to put such a value, and an edit of it would be dropped
        /// on save and silently revert on the next query. The row therefore reports those
        /// columns, by the payload name their editor would write, and the renderer draws them
        /// read-only.
        /// </remarks>
        /// <param name="entity">The object the row shows.</param>
        /// <param name="layout">The effective columns.</param>
        /// <param name="projection">The loaded class definitions and field values.</param>
        /// <returns>The row binding payload.</returns>
        private static IDictionary<string, object> BuildRowBinding
        (
            ObjectEntity entity,
            IReadOnlyList<ObjectTableColumnState> layout,
            ObjectTableProjection projection
        )
        {
            var blocked = layout
                .Select(x => x.Column)
                .Where(x => x.FieldIds.Count > 0 && !string.IsNullOrEmpty(x.Name))
                .Where(x => !projection.DefinesField(entity, x.FieldIds))
                .Select(x => x.Name);

            return new Dictionary<string, object>
            {
                ["readonly"] = string.Join(",", blocked)
            };
        }

        /// <summary>
        /// Returns the object CRUD endpoint addressed at the supplied object, which is what
        /// an inline cell edit PUTs its <c>{ name: value }</c> payload to.
        /// </summary>
        /// <param name="entity">The object the row shows.</param>
        /// <param name="request">The incoming request.</param>
        /// <returns>The bound endpoint address.</returns>
        private static IUri ResolveObjectRestUri(ObjectEntity entity, IRequest request)
        {
            var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Objects.Index>();

            return uri?
                .Add(new UriQuery("id", entity.Id.ToString()))
                .BindParameters(request);
        }

        /// <summary>
        /// Reads the column configuration payload of a <c>PUT</c>.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The payload, or <see langword="null"/> when the body carries none.</returns>
        private static RestApiTableConfigurePayload ReadConfigurePayload(IRequest request)
        {
            if (request is not Request raw ||
                raw.Content is not { Length: > 0 } content ||
                raw.Header?.ContentType?.Contains("application/json", StringComparison.OrdinalIgnoreCase) != true)
            {
                return null;
            }

            try
            {
                return JsonSerializer.Deserialize<RestApiTableConfigurePayload>(content);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// Parses an integer request parameter, falling back to a default when the parameter
        /// is missing or not a number.
        /// </summary>
        /// <param name="request">The request carrying the parameter.</param>
        /// <param name="name">The parameter name.</param>
        /// <param name="fallback">The value returned when parsing fails.</param>
        /// <returns>The parsed value, or <paramref name="fallback"/>.</returns>
        private static int ParseInt(IRequest request, string name, int fallback)
        {
            var raw = request?.GetParameter(name)?.Value;

            return int.TryParse(raw, out var value) ? value : fallback;
        }
    }
}
