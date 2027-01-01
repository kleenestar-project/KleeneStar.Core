using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Profile
{
    /// <summary>
    /// Serves the selectable start pages: the built-in one and the workspaces the caller may
    /// read.
    /// </summary>
    [Title("Start page")]
    public sealed class StartPage : RestApiSelection<Workspace>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public StartPage()
        {
        }

        /// <summary>
        /// Creates the database context the selection reads from.
        /// </summary>
        /// <returns>The query context.</returns>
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
        /// Narrows the workspaces by the searched name.
        /// </summary>
        /// <param name="filter">The search text.</param>
        /// <param name="query">The query to narrow.</param>
        /// <param name="request">The current request.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<Workspace> Filter(string filter, IQuery<Workspace> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "null")
            {
                return query;
            }

            return query.WhereContainsIgnoreCase(x => x.Name, filter);
        }

        /// <summary>
        /// Retrieves the built-in start page followed by the eligible workspaces.
        /// </summary>
        /// <param name="query">The query criteria; paging is applied by the base class.</param>
        /// <param name="context">The context in which the query is executed.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The selectable start pages; none for a caller who is not signed in.</returns>
        protected override IQueryable<RestApiSelectionItem> RetrieveItems
        (
            IQuery<Workspace> query,
            IQueryContext context,
            IRequest request
        )
        {
            if (CoreHub.SessionManager.GetCurrentIdentityId(request) == Guid.Empty)
            {
                return Enumerable.Empty<RestApiSelectionItem>().AsQueryable();
            }

            var builtIn = new RestApiSelectionItem
            {
                Id = StartPagePreference.BuiltIn,
                Icon = new IconHouse().Class,
                Text = I18N.Translate(request, "kleenestar.core:profile.startpage.builtin")
            };

            var workspaces = CoreHub.WorkspaceManager
                .GetWorkspaces(ContentVisibility.Restrict(query), context)
                .AsEnumerable()
                .Where(StartPagePreference.IsEligible)
                .Select(x => new RestApiSelectionItem
                {
                    Id = x.Id,
                    Text = x.Name,
                    Image = x.Icon?.Uri?.ToString()
                });

            return workspaces.Prepend(builtIn).AsQueryable();
        }
    }
}
