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

namespace KleeneStar.Core.WWW.Api._1_.ServicePortals
{
    /// <summary>
    /// The rows of the portal table.
    /// </summary>
    [Title("kleenestar.core:serviceportal.title")]
    [Cache]
    public sealed class Table : IRestApi
    {
        /// <summary>
        /// Returns the page of portals the search and the quickfilters leave.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The table.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var (items, page, size, total) = PortalListing.Page(request);

            return new RestApiTableResult()
            {
                Columns =
                [
                    Column(request, "name"),
                    Column(request, "description"),
                    Column(request, "state", new ValueChipTemplate(
                    [
                        State(request, "active", "success"),
                        State(request, "archived", "danger")
                    ]))
                ],
                Rows = [.. items.Select(item => new RestApiTableRow()
                {
                    Id = item.Id.ToString(),
                    PrimaryAction = new ActionModal("modal-form", PortalListing.Uri<global::KleeneStar.Core.WWW.Settings.Portals._portalid_.Index>(item.Id), TypeModalSize.Large).ToJson(),
                    Options = PortalListing.Options(request, item.Id),
                    Cells =
                    [
                        new RestApiTableCell() { Content = item.Name, Image = item.Icon?.Uri?.ToString() },
                        new RestApiTableCell() { Content = ProseText.ToPlainText(item.Description) ?? string.Empty },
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
