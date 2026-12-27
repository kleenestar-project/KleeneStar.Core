using KleeneStar.Core;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.ServiceRequests
{
    /// <summary>
    /// The quickfilters of the service requests: their states and the request types that have
    /// one.
    /// </summary>
    public sealed class Quickfilter : RestApiQuickfilter<Model.Entities.Template>
    {
        /// <summary>
        /// Returns the quickfilters.
        /// </summary>
        /// <param name="context">The query context.</param>
        /// <param name="request">The request.</param>
        /// <returns>The quickfilters.</returns>
        protected override IEnumerable<RestApiQuickfilterItem> RetrieveItems(IQueryContext context, IRequest request)
        {
            yield return State(request, ServiceRequestListing.ActiveFilter, "active");
            yield return State(request, ServiceRequestListing.ArchivedFilter, "archived");

            foreach (var portal in CoreHub.ServicePortalManager.MayManage(CoreHub.SessionManager.GetCurrentIdentityId(request)) ? CoreHub.ServicePortalManager.GetServicePortals() : [])
            {
                yield return new RestApiQuickfilterItem()
                {
                    Id = ServiceRequestListing.PortalFilterPrefix + portal.Id,
                    Name = portal.Name
                };
            }

            foreach (var type in ServiceRequestListing.All(request).DistinctBy(x => x.ClassId).OrderBy(x => x.RequestTypeName))
            {
                yield return new RestApiQuickfilterItem()
                {
                    Id = ServiceRequestListing.ClassFilterPrefix + type.ClassId,
                    Name = type.RequestTypeName
                };
            }
        }

        private static RestApiQuickfilterItem State(IRequest request, string id, string state)
        {
            return new RestApiQuickfilterItem()
            {
                Id = id,
                Name = I18N.Translate(request, "kleenestar.core:servicerequest.state." + state),
                Icon = ChoiceIcon.State(state)
            };
        }
    }
}
