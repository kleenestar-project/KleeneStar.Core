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

namespace KleeneStar.Core.WWW.Api._1_.Organizations
{
    /// <summary>
    /// The organizations as a list, sub-organizations beneath their parent.
    /// </summary>
    [Title("kleenestar.core:organization.title")]
    [Cache]
    public sealed class List : IRestApi
    {
        /// <summary>
        /// Answers one page of the list.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The list.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var (items, children, page, size, total) = OrganizationListing.Page(request);

            return new RestApiListResult<Model.Entities.Organization>()
            {
                Items = [.. items.Select(item => Item(request, item, children))],
                Pagination = new RestApiPaginationInfo()
                {
                    PageNumber = page,
                    PageSize = size,
                    TotalCount = total
                }
            }.ToResponse();
        }

        /// <summary>
        /// Builds the entry of an organization with those of its sub-organizations.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="item">The organization.</param>
        /// <param name="children">The sub-organizations by their parent.</param>
        /// <returns>The entry.</returns>
        private static RestApiListItem Item(IRequest request, Model.Entities.Organization item, ILookup<Guid, Model.Entities.Organization> children)
        {
            return new RestApiListItem()
            {
                Id = item.Id.ToString(),
                Text = item.Name,
                Image = InitialsAvatar.Of(item.Id, item.Name),
                Options = OrganizationListing.Options(request, item.Id),
                PrimaryAction = new ActionModal("modal-form", OrganizationListing.Uri<global::KleeneStar.Core.WWW.Settings.Organizations._organizationid_.Index>(item.Id), TypeModalSize.Large).ToJson(),
                Children = children[item.Id].Any() ? [.. children[item.Id].Select(child => Item(request, child, children))] : null
            };
        }
    }
}
