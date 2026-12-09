using System.Collections.Generic;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.RelationTypes
{
    /// <summary>
    /// The quickfilters of the relation administration of a class
    /// (<c>/api/1/relationtypes/quickfilter</c>). The relation types endpoint
    /// (<see cref="_classid_.Index"/>) applies them when the editor reads with <c>f</c>.
    /// </summary>
    /// <remarks>
    /// The filters do not depend on the class, so the address carries no class segment; it
    /// also stays clear of the sub-paths the relation types endpoint takes for itself.
    /// </remarks>
    [Cache]
    public sealed class Quickfilter : RestApiQuickfilter<Model.Entities.ObjectRelationType>
    {
        /// <summary>
        /// The identifier of the filter that keeps the active relation types.
        /// </summary>
        public const string ActiveId = "qf_active";

        /// <summary>
        /// The identifier of the filter that keeps the relation types at least one relation uses.
        /// </summary>
        public const string UsedId = "qf_used";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Quickfilter()
        {
        }

        /// <summary>
        /// Retrieves the quickfilters of the relation administration.
        /// </summary>
        /// <param name="context">The query context; the filters need none.</param>
        /// <param name="request">The request that provides the language.</param>
        /// <returns>The filters Active and In use.</returns>
        protected override IEnumerable<RestApiQuickfilterItem> RetrieveItems(IQueryContext context, IRequest request)
        {
            yield return new RestApiQuickfilterItem()
            {
                Id = ActiveId,
                Name = I18N.Translate(request, "kleenestar.core:relation.type.quickfilter.active")
            };

            yield return new RestApiQuickfilterItem()
            {
                Id = UsedId,
                Name = I18N.Translate(request, "kleenestar.core:relation.type.quickfilter.used")
            };
        }
    }
}
