using KleeneStar.Core.WebParameter;
using KleeneStar.Model;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WWW.Api._1_.Insights
{
    /// <summary>
    /// Provides a dropdown component for selecting insight items, supporting REST API integration, filtering, and URI
    /// generation.
    /// </summary>
    [Title("Insight")]
    [Cache]
    public sealed class Dropdown : RestApiDropdown<Model.Entities.Insight>
    {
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
        /// An enumerable collection of dropdown items, each representing an insight that matches the query. The
        /// collection is empty if no insights are found.
        /// </returns>
        protected override IEnumerable<RestApiDropdownItem> RetrieveItems(IQuery<Model.Entities.Insight> query, IQueryContext context, IRequest request)
        {
            // the caller's favorite marks; nobody signed in has no favorites, so the entries carry no favorite mark
            var ownerId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var favoriteIds = CoreHub.InsightManager?.GetFavoriteInsightIds(ownerId) ?? new HashSet<System.Guid>();

            // the menu leads into insights, so it offers only those that can be opened; one set
            // to deleted is found in the overview. The menu lists the favorites first
            return CoreHub.InsightManager?.GetInsights(global::KleeneStar.Core.WebPermission.ContentVisibility.Restrict(query), context)
                .Where(x => x.State == Model.Entities.InsightState.Active)
                .Select(x => new RestApiDropdownItem()
                {
                    Id = x.Id,
                    Text = x.Name,
                    Favorite = ownerId == System.Guid.Empty ? null : favoriteIds.Contains(x.Id),
                    Image = x.Icon?.Uri?.ToString(),
                    Uri = GetUri(x, request)?.ToString()
                });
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
        /// <returns>
        /// A query representing the filtered set of items that match the criteria defined by 
        /// the filter statement.
        /// </returns>
        protected override IQuery<Model.Entities.Insight> Filter(string filter, IQuery<Model.Entities.Insight> query, IRequest request)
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
        /// Gets the URI associated with the specified request and insight item.
        /// </summary>
        /// <param name="item">
        /// The insight item that provides context for generating the URI. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request for which to retrieve the URI. Cannot be null.
        /// </param>
        /// <returns>
        /// An object representing the URI for the given request and insight item, or null if no URI is available.
        /// </returns>
        private static IUri GetUri(Model.Entities.Insight item, IRequest request)
        {
            return CoreHub.GetUri<global::KleeneStar.Core.WWW.Insight._insightid_.Index>()?
                .BindParameters(new InsightIdParameter(item?.Id.ToString()));
        }
    }
}
