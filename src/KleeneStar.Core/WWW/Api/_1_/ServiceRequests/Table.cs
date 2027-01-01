using KleeneStar.Core;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.ServiceRequests
{
    /// <summary>
    /// The rows of the service request table.
    /// </summary>
    [Title("kleenestar.core:servicerequest.title")]
    [Cache]
    public sealed class Table : IRestApi
    {
        /// <summary>
        /// Returns the page of service requests the search and the quickfilters leave.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The table.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var (items, page, size, total) = ServiceRequestListing.Page(request);

            return new RestApiTableResult()
            {
                Columns =
                [
                    Column(request, "name"),
                    Column(request, "requesttype"),
                    Column(request, "priority"),
                    Column(request, "state", new ValueChipTemplate(
                    [
                        State(request, "active", "success"),
                        State(request, "archived", "danger")
                    ]))
                ],
                Rows = [.. items.Select(item => new RestApiTableRow()
                {
                    Id = item.Id.ToString(),
                    PrimaryAction = new ActionModal
                    (
                        "modal-form",
                        CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Index>()?.BindParameters(new TemplateIdParameter(item.Id)),
                        TypeModalSize.Large
                    ).ToJson(),
                    Options = ServiceRequestListing.Options(request, item.Id),
                    Cells =
                    [
                        new RestApiTableCell() { Content = item.Name, Image = item.Icon },
                        new RestApiTableCell() { Content = item.RequestTypeName },
                        new RestApiTableCell()
                        {
                            Content = item.Priority ?? string.Empty,
                            Icon = item.Priority is null
                                ? null
                                : ChoiceIcon.ClassOf(PortalPriorities.Icon(ServicePortalManager.GetPriorities(item.ClassId)
                                    .FirstOrDefault(x => string.Equals(x.Name, item.Priority, StringComparison.OrdinalIgnoreCase))))
                        },
                        new RestApiTableCell() { Content = item.Active ? "active" : "archived" }
                    ]
                })],
                Pagination = new RestApiPaginationInfo()
                {
                    PageNumber = page,
                    PageSize = size,
                    TotalCount = total
                }
            }.ToResponse();
        }

        private static RestApiTableColumn Column(IRequest request, string id, IRestApiTableColumnTemplate template = null)
        {
            return new RestApiTableColumn()
            {
                Id = id,
                Label = I18N.Translate(request, "kleenestar.core:servicerequest." + id),
                Visible = true,
                Template = template
            };
        }

        private static ValueChipTemplate.Item State(IRequest request, string state, string color)
        {
            return new ValueChipTemplate.Item()
            {
                Id = state,
                Text = I18N.Translate(request, "kleenestar.core:servicerequest.state." + state),
                Color = color,
                Symbol = ChoiceIcon.ClassOf(ChoiceIcon.State(state))
            };
        }
    }
}
