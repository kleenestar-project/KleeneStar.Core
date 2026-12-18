using KleeneStar.Core.WebFragment.Landing;
using KleeneStar.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Backs the data list of an entry-path page - my issues, the organization's issues, what was
    /// shared with me, what I am watching - with search, paging and the total the pager counts.
    /// </summary>
    /// <remarks>
    /// The page's list binds the framework's search box and pager (<c>BindSearch</c>,
    /// <c>BindPaging</c>), which send the term as <c>q</c> and the page as <c>p</c> to this
    /// endpoint; the page address itself never carries a query. The items are drawn on the client
    /// by the templates <see cref="LandingScopeItems"/> names. An anonymous request gets an empty
    /// list. Without an order the newest change leads.
    /// </remarks>
    public abstract class RestApiLandingScope : RestApiList<Model.Entities.Object>
    {
        /// <summary>
        /// Gets the slice the endpoint answers.
        /// </summary>
        protected abstract LandingSlice Slice { get; }

        /// <summary>
        /// Creates the query context the slice is read in.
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
        /// Returns the items of the requested page.
        /// </summary>
        /// <param name="query">The query, already carrying the search and the paging.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The items of the page.</returns>
        protected override IEnumerable<RestApiListItem> RetrieveItems(IQuery<Model.Entities.Object> query, IQueryContext context, IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty)
            {
                return [];
            }

            if (string.IsNullOrWhiteSpace(request?.GetParameter("o")?.Value))
            {
                query = query.OrderByDesc(x => x.Updated);
            }

            var entries = CoreHub.ObjectManager
                .GetObjects(Slice.Narrow(query, identityId), context)
                .ToList();

            return LandingScopeItems.Build(Slice, identityId, entries, request);
        }

        /// <summary>
        /// Counts the slice as searched, so the pager offers every page.
        /// </summary>
        /// <param name="query">The filtered query, without paging.</param>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The number of matching objects.</returns>
        protected override int RetrieveTotal(IQuery<Model.Entities.Object> query, IQueryContext context, IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            return identityId == Guid.Empty
                ? 0
                : CoreHub.ObjectManager.CountObjects(Slice.Narrow(query, identityId));
        }

        /// <summary>
        /// Narrows the slice to the typed term, matched in summary, key and description - the
        /// three fields the kind overviews search, so one term finds the same object on both.
        /// </summary>
        /// <param name="filter">The typed term.</param>
        /// <param name="query">The query to narrow.</param>
        /// <param name="request">The request.</param>
        /// <returns>The narrowed query.</returns>
        protected override IQuery<Model.Entities.Object> Filter(string filter, IQuery<Model.Entities.Object> query, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(filter) || filter == "null")
            {
                return query;
            }

            var needle = filter.Trim().ToLower();

            return query.Where
            (
                x => (x.Summary ?? string.Empty).ToLower().Contains(needle) ||
                     (x.Key ?? string.Empty).ToLower().Contains(needle) ||
                     (x.Description ?? string.Empty).ToLower().Contains(needle)
            );
        }
    }
}
