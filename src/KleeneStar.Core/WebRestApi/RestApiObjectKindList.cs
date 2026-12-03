using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebHierarchy;
using KleeneStar.Core.WebParameter;
using KleeneStar.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Project-wide base for the object list endpoint of a kind's overview tab control:
    /// the workspace's objects of the <see cref="Kind"/> as a vertical frame list. A
    /// concrete subclass only fixes the kind it lists (issue, asset, …); each concrete
    /// endpoint registers at its own route, so the base must stay abstract (an endpoint
    /// that derived from another endpoint would shadow the base route).
    /// </summary>
    public abstract class RestApiObjectKindList : RestApiList<Model.Entities.Object>
    {
        /// <summary>
        /// The tree of a request's hierarchy path, built once: the base asks for the total and
        /// then for the page, and both are read off the same tree.
        /// </summary>
        private static readonly ConditionalWeakTable<IRequest, Arrangement> _arranged = new();

        /// <summary>
        /// The tree a hierarchy path built for a request: its root rows and the columns a group
        /// row names.
        /// </summary>
        /// <param name="Roots">The root rows, ordered.</param>
        /// <param name="Catalog">The columns of the view, or null when the list is flat.</param>
        private sealed record Arrangement(IReadOnlyList<HierarchyNode> Roots, ObjectTableColumnCatalog Catalog);

        /// <summary>
        /// Gets the persisted kind key the list is scoped to (e.g.
        /// <see cref="Model.Entities.ObjectKind.Issue"/>).
        /// </summary>
        protected abstract string Kind { get; }

        /// <summary>
        /// Gets the key the quickfilters a user defined for this view are stored under, or
        /// <see langword="null"/> when the view offers none. The bar and this endpoint have to
        /// agree on it.
        /// </summary>
        protected virtual string ViewKey => null;

        /// <summary>
        /// Creates a new instance of an object that implements the IQueryContext interface.
        /// </summary>
        /// <returns>An IQueryContext instance that can be used to execute queries.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Returns how a WQL statement is turned into a query: translatable, because the
        /// query runs against the database.
        /// </summary>
        protected override WqlQueryMode QueryMode => WqlQueryMode.Translatable;

        /// <summary>
        /// Retrieves the list items: the workspace's objects of the endpoint's kind, arranged as
        /// the hierarchy path of the request (<c>h</c>) describes, or else with an object that
        /// owns another shown as a tree node above it.
        /// </summary>
        /// <remarks>
        /// A hierarchy path builds its tree over all matches and pages its roots, as the table
        /// does. Without one, the nesting is built inside the page the base handed over rather than across the
        /// whole result, because the base pages the query before this method sees it. An
        /// object whose parent landed on another page therefore shows at the top level rather
        /// than beneath it — it is never lost, only drawn flat. The table, which pages over
        /// roots itself, has no such boundary; see
        /// <see cref="RestApiObjectKindTable"/>.
        /// </remarks>
        /// <param name="query">The query (carries the applied search filter and paging).</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The list items, each opening its object detail page when selected.</returns>
        protected override IEnumerable<RestApiListItem> RetrieveItems(IQuery<Model.Entities.Object> query, IQueryContext context, IRequest request)
        {
            // the hierarchy path the quickbar chose builds the tree, as it does for the table;
            // paging counts roots, so a parent is never split from its children
            var skip = query.Skip ?? 0;
            var take = query.Take;
            var arranged = Arrange(query, context, request);

            if (arranged is not null)
            {
                var roots = arranged.Roots.Skip(skip);

                return [.. (take is { } count ? roots.Take(count) : roots).Select(x => ToItem(x, arranged.Catalog, request))];
            }

            var page = CoreHub.ObjectManager.GetObjects(Scope(query, request), context).ToList();

            var children = page
                .Where(x => x.ParentId is not null)
                .GroupBy(x => x.ParentId.Value)
                .ToDictionary(x => x.Key, x => (IReadOnlyList<Model.Entities.Object>)x.ToList());
            var present = page.Select(x => x.Id).ToHashSet();

            return page
                .Where(x => x.ParentId is null || !present.Contains(x.ParentId.Value))
                .Select(x => ToItem(x, children, request, null));
        }

        /// <summary>
        /// Projects an object to a list item, together with the objects nested beneath it.
        /// </summary>
        /// <param name="entity">The object to project.</param>
        /// <param name="children">The objects of the page grouped by their parent.</param>
        /// <param name="request">The request used to resolve the preview address.</param>
        /// <param name="ancestors">The objects already on the path from the root, or null at it.</param>
        /// <returns>The list item.</returns>
        private static RestApiListItem ToItem
        (
            Model.Entities.Object entity,
            IReadOnlyDictionary<Guid, IReadOnlyList<Model.Entities.Object>> children,
            IRequest request,
            HashSet<Guid> ancestors
        )
        {
            // a parent chain that loops back on itself would otherwise recurse forever
            var path = ancestors is null ? new HashSet<Guid>() : new HashSet<Guid>(ancestors);
            path.Add(entity.Id);

            List<Model.Entities.Object> nested = children.TryGetValue(entity.Id, out var found)
                ? [.. found.Where(x => !path.Contains(x.Id))]
                : [];

            var item = ObjectItem(entity, request);

            item.Children = nested.Count == 0
                ? null
                : [.. nested.Select(x => ToItem(x, children, request, path))];

            return item;
        }

        /// <summary>
        /// Projects an object to a list item that opens its preview when selected.
        /// </summary>
        /// <param name="entity">The object.</param>
        /// <param name="request">The request used to resolve the preview address.</param>
        /// <returns>The list item, without the items nested beneath it.</returns>
        private static RestApiListItem ObjectItem(Model.Entities.Object entity, IRequest request)
        {
            return new RestApiListItem()
            {
                Id = entity.Id.ToString(),
                Text = entity.Summary,
                Image = ObjectIcon.Uri(entity),
                // the selection is handed to the master-detail composite rather than
                // written into the frame, so it stays the single owner of the selection.
                // the pane is fed the reduced view rather than the full reading view: the
                // frame embeds a page's main content region, and that region of the reading
                // view is written for a full-width column
                PrimaryAction = new ActionMasterDetail(ListDetailControl.ControlId)
                {
                    Uri = global::KleeneStar.Core.CoreHub.ObjectKindManager
                        .ResolvePreviewUri(entity)
                        .BindParameters(request),
                    Item = entity.Id.ToString()
                }.ToJson()
            };
        }

        /// <summary>
        /// Returns how many objects the list holds in total, before paging narrows it, so the
        /// pager offers every page rather than only the one it was handed.
        /// </summary>
        /// <param name="query">The filtered query, without paging applied.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The number of objects in the whole result.</returns>
        protected override int RetrieveTotal(IQuery<Model.Entities.Object> query, IQueryContext context, IRequest request)
        {
            return Arrange(query, context, request) is { } arranged
                ? arranged.Roots.Count
                : CoreHub.ObjectManager.GetObjects(Scope(query, request), context).Count();
        }

        /// <summary>
        /// Arranges the matches of the list as the hierarchy path of the request (<c>h</c>)
        /// describes, as the table does: the presets and the paths a user defined for the view,
        /// the flat preset as the flat list. Without a path the list keeps its own nesting of
        /// sub-objects within the page.
        /// </summary>
        /// <param name="query">The filtered query; its paging is left out, since the tree is built over all matches.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request naming the path.</param>
        /// <returns>The tree, or null when the request names no path.</returns>
        private Arrangement Arrange(IQuery<Model.Entities.Object> query, IQueryContext context, IRequest request)
        {
            var option = request?.GetParameter("h")?.Value;

            if (string.IsNullOrWhiteSpace(option) || option == "null")
            {
                return null;
            }

            if (_arranged.TryGetValue(request, out var cached))
            {
                return cached;
            }

            var matches = CoreHub.ObjectManager.GetObjects(Scope(query.WithPaging(0, int.MaxValue), request), context).ToList();
            var definition = HierarchyPathSupport.Resolve(option, ViewKey, request);
            var arrangement = new Arrangement([.. matches.Select(x => HierarchyNode.Of(x))], null);

            if (definition is not null)
            {
                // the objects of the lifecycle scope, which a path may show as context above a match
                var filters = request.GetParameter("f")?.Value?
                    .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
                var state = filters.Contains(ObjectKindQuickfilter.ArchivedId, StringComparer.OrdinalIgnoreCase)
                    ? Model.Entities.WorkspaceState.Archived
                    : Model.Entities.WorkspaceState.Active;
                var population = CoreHub.ObjectManager.GetObjects(Scope(new Query<Model.Entities.Object>(), request), context)
                    .Where(x => x.State == state)
                    .ToList();

                var workspaceId = CoreHub.WorkspaceManager.GetWorkspaceByKey(request.GetParameter<WorkspaceKeyParameter>()?.Value)?.Id;
                var catalog = workspaceId is not null
                    ? ObjectTableColumnCatalog.Build(workspaceId, Kind, request)
                    : ObjectTableColumnCatalog.Build(population.Select(x => x.ClassId).Distinct(), request);

                // every level keeps the order the list was asked for
                var rank = new Dictionary<Guid, int>();

                foreach (var match in matches)
                {
                    rank.TryAdd(match.Id, rank.Count);
                }

                var built = HierarchyPathBuilder.Build
                (
                    definition,
                    HierarchyBuildContext.Create(HierarchyPresentation.Classes(workspaceId, Kind, population), population, ObjectTableGrouping.Reader(catalog, population)),
                    matches,
                    x => x.OrderBy(o => rank.TryGetValue(o.Id, out var position) ? position : int.MaxValue)
                );

                if (built is not null)
                {
                    arrangement = new Arrangement(built.Roots, catalog);
                }
            }

            _arranged.AddOrUpdate(request, arrangement);

            return arrangement;
        }

        /// <summary>
        /// Projects a row of the tree to a list item, with the items nested beneath it. A folder,
        /// a group and a class are no records: they carry no action, which tells them apart
        /// from an object in the list (<c>kleenestar.css</c>).
        /// </summary>
        /// <param name="node">The row.</param>
        /// <param name="catalog">The columns of the view, which name a group's column.</param>
        /// <param name="request">The request used to resolve localized content and addresses.</param>
        /// <returns>The list item.</returns>
        private static RestApiListItem ToItem(HierarchyNode node, ObjectTableColumnCatalog catalog, IRequest request)
        {
            var item = node.IsClass
                ? new RestApiListItem { Id = $"class:{node.Class.Id}", Text = node.Class.Name, Image = node.Class.Icon?.Uri?.ToString() }
                : node.IsGroup
                    ? new RestApiListItem
                    {
                        Id = $"group:{node.Group.Id}",
                        Text = HierarchyPresentation.GroupText(node, catalog?.Columns.FirstOrDefault(x => string.Equals(x.Id, node.Group.Field, StringComparison.OrdinalIgnoreCase))?.Label, request),
                        Icon = new IconLayers().Class
                    }
                    : node.IsFolder
                        ? new RestApiListItem { Id = $"folder:{node.Folder.Id}", Text = node.Folder.Name, Icon = new IconFolder().Class }
                        : ObjectItem(node.Object, request);

            // the builder orders every level, so the items below keep its order
            item.Children = node.Children.Count == 0
                ? null
                : [.. node.Children.Select(x => ToItem(x, catalog, request))];
            item.Context = node.IsContext;

            return item;
        }

        /// <summary>
        /// Narrows a query to the workspace the request addresses, to the endpoint's kind and,
        /// when the address names a class, to that class and its descendants;
        /// an insight's list overrides it with the objects its query selects.
        /// </summary>
        /// <remarks>
        /// The scope is applied here rather than in <see cref="Filter(string, IQuery{Model.Entities.Object}, IRequest)"/>
        /// because the count and the page have to agree on it: a total counted over a wider set
        /// than the page is drawn from promises pages that do not exist.
        /// </remarks>
        /// <param name="query">The query to narrow.</param>
        /// <param name="request">The request naming the workspace.</param>
        /// <returns>The narrowed query.</returns>
        protected virtual IQuery<Model.Entities.Object> Scope(IQuery<Model.Entities.Object> query, IRequest request)
        {
            var key = request.GetParameter<WorkspaceKeyParameter>();
            var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(key?.Value);
            var id = workspace?.Id ?? Guid.Empty;

            return ObjectClassFilter.Apply
            (
                query
                    .WhereEquals(x => x.WorkspaceId, id)
                    .WhereEquals(x => x.Kind, Kind),
                request
            );
        }

        /// <summary>
        /// Applies the specified filter criteria to the given query object.
        /// </summary>
        /// <param name="filter">A string representing the filter expression to apply.</param>
        /// <param name="query">The query object to which the filter will be applied.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>A query representing the filtered set of items.</returns>
        protected override IQuery<Model.Entities.Object> Filter(string filter, IQuery<Model.Entities.Object> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "null")
            {
                return query;
            }

            // the same three fields the table searches, so the presentations of one view
            // answer the same term with the same set - a summary-only search made the
            // tile and the list report fewer hits than the table for the same word
            var needle = filter.ToLower();

            return query.Where
            (
                x => (x.Summary ?? string.Empty).ToLower().Contains(needle) ||
                     (x.Key ?? string.Empty).ToLower().Contains(needle) ||
                     (x.Description ?? string.Empty).ToLower().Contains(needle)
            );
        }

        /// <summary>
        /// Applies the quickfilter chips the client reports as active.
        /// </summary>
        /// <remarks>
        /// The bar is shared with the table view of the same tab, so the chips have to mean the
        /// same thing here; without this override the base ignores them and a click answers with
        /// the unfiltered result.
        /// </remarks>
        /// <param name="filters">The quickfilter ids reported as active.</param>
        /// <param name="query">The query to narrow.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<Model.Entities.Object> Filter(IEnumerable<string> filters, IQuery<Model.Entities.Object> query, IRequest request)
        {
            return ObjectKindQuickfilter.Apply(query, filters, request, ViewKey);
        }
    }
}
