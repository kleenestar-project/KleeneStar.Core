using KleeneStar.Core;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebIdentity;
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

namespace KleeneStar.Core.WWW.Api._1_.Organizations
{
    /// <summary>
    /// The rows of the organization table.
    /// </summary>
    [Title("kleenestar.core:organization.title")]
    [Cache]
    public sealed class Table : IRestApi
    {
        /// <summary>
        /// Builds the row of an organization with those of its sub-organizations.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="item">The organization.</param>
        /// <param name="children">The sub-organizations by their parent.</param>
        /// <param name="responsibility">Who is responsible for what.</param>
        /// <returns>The row.</returns>
        private static RestApiTableRow Row(IRequest request, Model.Entities.Organization item, ILookup<Guid, Model.Entities.Organization> children, Responsibility responsibility)
        {
            return new RestApiTableRow()
            {
                Id = item.Id.ToString(),
                PrimaryAction = new ActionModal("modal-form", OrganizationListing.Uri<global::KleeneStar.Core.WWW.Settings.Organizations._organizationid_.Index>(item.Id), TypeModalSize.Large).ToJson(),
                Options = OrganizationListing.Options(request, item.Id),
                Cells =
                [
                    new RestApiTableCell() { Content = item.Name, Image = InitialsAvatar.Of(item.Id, item.Name) },
                    new RestApiTableCell() { Content = responsibility.NamesOf(item, OrganizationResponsibility.Head).ToArray() },
                    new RestApiTableCell() { Content = ProseText.ToPlainText(item.Description) ?? string.Empty },
                    new RestApiTableCell() { Content = CoreHub.OrganizationManager.MembersOf(item).Count.ToString() }
                ],
                Children = children[item.Id].Any() ? [.. children[item.Id].Select(child => Row(request, child, children, responsibility))] : null
            };
        }

        /// <summary>
        /// Returns the page of organizations the search and the quickfilters leave.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The table.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var (items, children, page, size, total) = OrganizationListing.Page(request);
            var responsibility = Responsibility.Load();

            return new RestApiTableResult()
            {
                Columns =
                [
                    Column(request, "name"),
                    Column(request, "head", TableTemplates.Names()),
                    Column(request, "description"),
                    Column(request, "members")
                ],
                Rows = [.. items.Select(item => Row(request, item, children, responsibility))],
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
                Label = I18N.Translate(request, id is "members" or "head" ? "kleenestar.core:organization." + id : "kleenestar.core:servicerequest." + id),
                Visible = true,
                Template = template
            };
        }
    }
}
