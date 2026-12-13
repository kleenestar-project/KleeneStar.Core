using KleeneStar.Core.WebRestApi;
using System.Collections.Generic;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Workspaces
{
    /// <summary>
    /// Provides a quick filter implementation for workspace entities in the REST API. 
    /// This class enables filtering of workspace items using predefined criteria.
    /// </summary>
    public sealed class Quickfilter : RestApiQuickfilter<Model.Entities.Workspace>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Quickfilter()
        {
        }

        /// <summary>
        /// Retrieves a queryable collection of index items.
        /// </summary>
        /// <param name="context">
        /// The context in which the query is executed. Provides additional information or constraints 
        /// for the retrieval operation. Cannot be null.
        /// </param>
        /// <param name="request">
        /// The request that provides the operational context.
        /// </param>
        /// <returns>
        /// An enumerable collection of quick filter items that match the 
        /// specified context and request. The collection may be empty if 
        /// no items are found.
        /// </returns>
        protected override IEnumerable<RestApiQuickfilterItem> RetrieveItems(IQueryContext context, IRequest request)
        {
            yield return new RestApiQuickfilterItem()
            {
                Id = "qf_active",
                Name = "Active"
            };

            // abstract workspaces are bases, not places to work in: the lists leave them out
            // unless this filter asks for them (WorkspaceListFilter)
            yield return new RestApiQuickfilterItem()
            {
                Id = WorkspaceListFilter.AbstractFilterId,
                Name = I18N.Translate(request, "kleenestar.core:workspace.quickfilter.abstract.label")
            };

            // the personal workspaces of the accounts can crowd out the shared ones
            yield return new RestApiQuickfilterItem()
            {
                Id = WorkspaceListFilter.HidePersonalFilterId,
                Name = I18N.Translate(request, "kleenestar.core:workspace.quickfilter.hidepersonal.label")
            };
        }
    }
}
