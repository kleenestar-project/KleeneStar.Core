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
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.ServiceRequests
{
    /// <summary>
    /// The entries of the service request list; choosing one shows it beside the list.
    /// </summary>
    [Title("kleenestar.core:servicerequest.title")]
    [Cache]
    public sealed class List : IRestApi
    {
        /// <summary>
        /// Returns the page of service requests the search and the quickfilters leave.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The list.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var (items, page, size, total) = ServiceRequestListing.Page(request);

            return new RestApiListResult<Model.Entities.Template>()
            {
                Items = [.. items.Select(item => new RestApiListItem()
                {
                    Id = item.Id.ToString(),
                    Text = item.Name,
                    Image = item.Icon,
                    Icon = item.Icon is null ? ChoiceIcon.ClassOf(ChoiceIcon.State(item.Active ? "active" : "archived")) : null,
                    Options = ServiceRequestListing.Options(request, item.Id),
                    PrimaryAction = new ActionMasterDetail(ListDetailControl.ControlId)
                    {
                        Uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Preview.Index>()?
                            .BindParameters(new TemplateIdParameter(item.Id)),
                        Item = item.Id.ToString()
                    }.ToJson()
                })],
                Pagination = new RestApiPaginationInfo()
                {
                    PageNumber = page,
                    PageSize = size,
                    TotalCount = total
                }
            }.ToResponse();
        }
    }
}
