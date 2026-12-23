using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Fields
{
    /// <summary>
    /// Represents a selectable access modifier for use in REST API selection scenarios.
    /// </summary>
    [Title("Field access modifier")]
    public sealed class AccessModifier : RestApiSelection<Model.Entities.Field>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public AccessModifier()
        {
        }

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
        /// An enumerable collection of selection items that satisfy the query 
        /// criteria. The collection is empty if no items match.
        /// </returns>
        protected override IQuery<Model.Entities.Field> Filter(string filter, IQuery<Model.Entities.Field> query, IRequest request)
        {
            return query;
        }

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
        /// An enumerable collection of selection items that satisfy the query 
        /// criteria. The collection is empty if no items match.
        /// </returns>
        protected override IQueryable<RestApiSelectionItem> RetrieveItems(IQuery<Model.Entities.Field> query, IQueryContext context, IRequest request)
        {
            var list = new List<RestApiSelectionItem>()
            {
                new()
                {
                    Id = Model.Entities.AccessModifier.Public.Id(),
                    Text = I18N.Translate(request, Model.Entities.AccessModifier.Public.Text()),
                    Color = Model.Entities.AccessModifier.Public.Color(),
                    Icon = ChoiceIcon.ClassOf(Model.Entities.AccessModifier.Public)
                },
                new()
                {
                    Id = Model.Entities.AccessModifier.Protected.Id(),
                    Text = I18N.Translate(request, Model.Entities.AccessModifier.Protected.Text()),
                    Color = Model.Entities.AccessModifier.Protected.Color(),
                    Icon = ChoiceIcon.ClassOf(Model.Entities.AccessModifier.Protected)
                },
                new()
                {
                    Id = Model.Entities.AccessModifier.Private.Id(),
                    Text = I18N.Translate(request, Model.Entities.AccessModifier.Private.Text()),
                    Color = Model.Entities.AccessModifier.Private.Color(),
                    Icon = ChoiceIcon.ClassOf(Model.Entities.AccessModifier.Private)
                },
                new()
                {
                    Id = Model.Entities.AccessModifier.Internal.Id(),
                    Text = I18N.Translate(request, Model.Entities.AccessModifier.Internal.Text()),
                    Color = Model.Entities.AccessModifier.Internal.Color(),
                    Icon = ChoiceIcon.ClassOf(Model.Entities.AccessModifier.Internal)
                }
            };

            return list.AsQueryable();
        }
    }
}
