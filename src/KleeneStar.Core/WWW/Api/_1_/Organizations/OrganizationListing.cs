using KleeneStar.Core.WebRestApi;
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
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Organizations
{
    /// <summary>
    /// What the table, the list and the quickfilter of the organizations share.
    /// </summary>
    internal static class OrganizationListing
    {

        /// <summary>
        /// Returns one page of the organizations as a tree. The pages count the organizations at
        /// the top; each brings everything beneath it. A search keeps the matches together with
        /// the organizations above them, which say where a match stands.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The roots of the page, the children of an organization and the paging.</returns>
        public static (IReadOnlyList<Model.Entities.Organization> Items, ILookup<Guid, Model.Entities.Organization> Children, int Page, int Size, int Total) Page(IRequest request)
        {
            var page = Math.Max(0, int.TryParse(request.GetParameter("p")?.Value, out var p) ? p : 0);
            var size = int.TryParse(request.GetParameter("l")?.Value, out var l) && l > 0 ? l : 50;
            var search = request.GetParameter("q")?.Value;
            List<Model.Entities.Organization> all = AccountAuthorization.IsAdministrator(request)
                ? [.. CoreHub.OrganizationManager.GetOrganizations().OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)]
                : [];
            var byId = all.ToDictionary(x => x.Id);

            if (!string.IsNullOrWhiteSpace(search) && search != "null")
            {
                var shown = new HashSet<Guid>();

                foreach (var match in all.Where(x => x.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (ProseText.ToPlainText(x.Description)?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)))
                {
                    var current = match;

                    while (current is not null && shown.Add(current.Id))
                    {
                        current = current.ParentId is Guid above ? byId.GetValueOrDefault(above) : null;
                    }
                }

                all = [.. all.Where(x => shown.Contains(x.Id))];
                byId = all.ToDictionary(x => x.Id);
            }

            // one whose parent is gone stands at the top
            var roots = all.Where(x => x.ParentId is not Guid parent || !byId.ContainsKey(parent)).ToList();
            var children = all.Where(x => x.ParentId is not null).ToLookup(x => x.ParentId.Value);

            return ([.. roots.Skip((int)Math.Min(int.MaxValue, (long)page * size)).Take(size)], children, page, size, roots.Count);
        }

        /// <summary>
        /// Returns the address of a page of a portal.
        /// </summary>
        /// <typeparam name="TPage">The page.</typeparam>
        /// <param name="id">The portal.</param>
        /// <returns>The address.</returns>
        public static IUri Uri<TPage>(Guid id) where TPage : WebExpress.WebCore.WebPage.IPage<WebExpress.WebApp.WebPage.VisualTreeWebApp>
        {
            return CoreHub.GetUri<TPage>()?.BindParameters(new OrganizationIdParameter(id));
        }

        /// <summary>
        /// Returns the actions of the "..." menu of a portal.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="id">The portal.</param>
        /// <returns>The options.</returns>
        public static IReadOnlyList<Dictionary<string, object>> Options(IRequest request, Guid id)
        {
            RestApiOption[] options =
            [
                new RestApiOptionEdit(request)
                {
                    PrimaryAction = new ActionModal("modal-form", Uri<global::KleeneStar.Core.WWW.Settings.Organizations._organizationid_.Index>(id), TypeModalSize.Large)
                },
                new RestApiOptionSeparator(request),
                new RestApiOptionDelete(request)
                {
                    PrimaryAction = new ActionModal("modal-form", Uri<global::KleeneStar.Core.WWW.Settings.Organizations._organizationid_.Delete.Index>(id))
                }
            ];

            return [.. options.Select(x => x.ToJson())];
        }
    }
}
