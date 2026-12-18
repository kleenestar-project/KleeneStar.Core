using KleeneStar.Core.WebParameter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WWW.Api._1_.Workspaces
{
    /// <summary>
    /// Provides a dropdown component for selecting Workspace items, supporting REST API integration, filtering, and URI
    /// generation.
    /// </summary>
    /// <remarks>
    /// The dropdown is personal to the calling identity. With no search text it surfaces the most
    /// recently visited workspaces first, newest first (a visit to any of a workspace's subpages —
    /// its content, an object detail page, its class management — counts); any favorites that have
    /// not been visited recently are appended so they are never hidden. As soon as a search term is
    /// supplied the dropdown switches to a full-text search across every workspace. When the
    /// identity has no bookmarks yet it falls back to the full list so the dropdown is never empty
    /// on first use. Abstract workspaces are never offered: they are bases for other workspaces
    /// and hold no objects of their own. Every entry of a signed-in caller says whether it is a favorite
    /// (<c>favorite</c>): the menu lists the favorites first and toggles the favorite through
    /// <see cref="Favorite"/>.
    /// </remarks>
    [Title("Workspace")]
    [Cache]
    public sealed class Dropdown : RestApiDropdown<Workspace>
    {
        /// <summary>
        /// The maximum number of recently visited workspaces shown below the favorites.
        /// </summary>
        private const int MaxRecent = 10;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Dropdown()
        {
        }

        /// <summary>
        /// Creates a new instance of an object that implements the IQueryContext interface.
        /// </summary>
        /// <returns>
        /// An IQueryContext instance that can be used to execute queries.
        /// </returns>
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
        /// Retrieves a queryable collection of index items that match the specified query criteria.
        /// </summary>
        /// <param name="query">
        /// An object containing the query parameters used to filter and select index items. Cannot
        /// be null.
        /// </param>
        /// <param name="context">
        /// The context in which the query is executed. Provides additional information or constraints
        /// for the retrieval operation. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request that provides the operational context.
        /// </param>
        /// <returns>
        /// An enumerable collection of dropdown items, each representing a workspace that matches the query. The
        /// collection is empty if no workspaces are found.
        /// </returns>
        protected override IEnumerable<RestApiDropdownItem> RetrieveItems(IQuery<Workspace> query, IQueryContext context, IRequest request)
        {
            var filter = request?.GetParameter("q")?.Value;
            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var favorites = ownerId == Guid.Empty ? [] : CoreHub.WorkspaceManager.GetFavoriteWorkspaces(ownerId);
            var favoriteIds = favorites.Select(x => x.Id).ToHashSet();

            // nobody signed in has no favorites, so the entries carry no favorite mark
            bool? IsFavorite(Workspace workspace) => ownerId == Guid.Empty ? null : favoriteIds.Contains(workspace.Id);

            // an abstract workspace is a base for others and no place to work in: the dropdown
            // never offers it, neither in a search nor among the visits and favorites
            query = query.Where(x => !x.Abstract);

            // when the user is searching, keep the full searchable list across all workspaces
            if (!string.IsNullOrWhiteSpace(filter) && filter != "null")
            {
                return CoreHub.WorkspaceManager?.GetWorkspaces(global::KleeneStar.Core.WebPermission.ContentVisibility.Restrict(query), context)
                    .Select(x => ToItem(x, request, IsFavorite(x)));
            }

            // otherwise surface the personal shortcuts: recent visits first (newest first), then
            // any favorites not visited recently

            var seen = new HashSet<Guid>();
            var items = new List<RestApiDropdownItem>();

            foreach (var recent in CoreHub.WorkspaceManager.GetRecentWorkspaces(ownerId, MaxRecent))
            {
                if (recent is not null && !recent.Abstract && global::KleeneStar.Core.WebPermission.ContentVisibility.MayRead(recent.Id) && seen.Add(recent.Id))
                {
                    items.Add(ToItem(recent, request, IsFavorite(recent)));
                }
            }

            foreach (var favorite in favorites)
            {
                if (favorite is not null && !favorite.Abstract && global::KleeneStar.Core.WebPermission.ContentVisibility.MayRead(favorite.Id) && seen.Add(favorite.Id))
                {
                    items.Add(ToItem(favorite, request, IsFavorite(favorite)));
                }
            }

            // fall back to the full list when the identity has no bookmarks yet, so the
            // dropdown is never empty on first use
            if (items.Count == 0)
            {
                return CoreHub.WorkspaceManager?.GetWorkspaces(global::KleeneStar.Core.WebPermission.ContentVisibility.Restrict(query), context)
                    .Select(x => ToItem(x, request, IsFavorite(x)));
            }

            return items;
        }

        /// <summary>
        /// Applies the specified filter criteria to the given query object.
        /// </summary>
        /// <param name="filter">
        /// A string representing the filter expression to apply. The format and supported
        /// operators depend on the implementation.
        /// </param>
        /// <param name="query">
        /// The query object to which the filter will be applied.
        /// </param>
        /// <param name="request">
        /// The request that provides the operational context for resolving
        /// the appropriate REST API URI.
        /// </param>
        /// /// <returns>
        /// A query representing the filtered set of items that match the criteria defined by
        /// the filter statement.
        /// </returns>
        protected override IQuery<Workspace> Filter(string filter, IQuery<Workspace> query, IRequest request)
        {
            if (filter is null || filter == "null")
            {
                return query;
            }

            return query.WhereContainsIgnoreCase
            (
                x => x.Name, filter
            );
        }

        /// <summary>
        /// Projects a workspace onto a dropdown item.
        /// </summary>
        /// <param name="workspace">The workspace to project. Cannot be null.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <param name="favorite">
        /// Whether the workspace is a favorite of the caller, or <see langword="null"/> when the
        /// caller has no favorites, which leaves the entry without a favorite mark.
        /// </param>
        /// <returns>The dropdown item.</returns>
        private static RestApiDropdownItem ToItem(Workspace workspace, IRequest request, bool? favorite)
        {
            return new RestApiDropdownItem()
            {
                Id = workspace.Id,
                Text = workspace.Name,
                Favorite = favorite,
                Image = workspace.Icon?.Uri?.ToString(),
                Uri = GetUri(workspace, request)?.ToString()
            };
        }

        /// <summary>
        /// Gets the URI associated with the specified request and index item.
        /// </summary>
        /// <param name="item">
        /// The index item that provides context for generating the URI. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request for which to retrieve the URI. Cannot be null.
        /// </param>
        /// <returns>
        /// An object representing the URI for the given request and index item, or null if no URI is available.
        /// </returns>
        private static IUri GetUri(Workspace item, IRequest request)
        {
            // a workspace opens on the document overview, which shows its home page
            return CoreHub.GetUri<global::KleeneStar.Core.WWW.Documents._workspacekey_.Index>()?
                .BindParameters(new WorkspaceKeyParameter(item?.Key));
        }
    }
}
