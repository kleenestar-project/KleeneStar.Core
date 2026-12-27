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

namespace KleeneStar.Core.WWW.Api._1_.ServicePortals
{
    /// <summary>
    /// What the table, the list and the quickfilter of the portals share.
    /// </summary>
    internal static class PortalListing
    {
        public const string ActiveFilter = "qf_active";
        public const string ArchivedFilter = "qf_archived";

        /// <summary>
        /// Returns the requested page of the matching portals.
        /// </summary>
        /// <param name="request">The request, with the parameters q, f, p and l.</param>
        /// <returns>The page, its number and size, and the number of all matches.</returns>
        public static (IReadOnlyList<ServicePortal> Items, int Page, int Size, int Total) Page(IRequest request)
        {
            var page = Math.Max(0, int.TryParse(request.GetParameter("p")?.Value, out var p) ? p : 0);
            var size = int.TryParse(request.GetParameter("l")?.Value, out var l) && l > 0 ? l : 50;
            var search = request.GetParameter("q")?.Value;
            var chosen = (request.GetParameter("f")?.Value ?? string.Empty)
                .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var active = chosen.Contains(ActiveFilter);
            IEnumerable<ServicePortal> items = CoreHub.ServicePortalManager.MayManage(CoreHub.SessionManager.GetCurrentIdentityId(request))
                ? CoreHub.ServicePortalManager.GetServicePortals()
                : [];

            if (!string.IsNullOrWhiteSpace(search) && search != "null")
            {
                items = items.Where(x => x.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || (ProseText.ToPlainText(x.Description)?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false));
            }

            if (active != chosen.Contains(ArchivedFilter))
            {
                items = items.Where(x => x.Active == active);
            }

            var matches = items.ToList();

            return ([.. matches.Skip((int)Math.Min(int.MaxValue, (long)page * size)).Take(size)], page, size, matches.Count);
        }

        /// <summary>
        /// Returns the address of a page of a portal.
        /// </summary>
        /// <typeparam name="TPage">The page.</typeparam>
        /// <param name="id">The portal.</param>
        /// <returns>The address.</returns>
        public static IUri Uri<TPage>(Guid id) where TPage : WebExpress.WebCore.WebPage.IPage<WebExpress.WebApp.WebPage.VisualTreeWebApp>
        {
            return CoreHub.GetUri<TPage>()?.BindParameters(new ServicePortalIdParameter(id));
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
                    PrimaryAction = new ActionModal("modal-form", Uri<global::KleeneStar.Core.WWW.Settings.Portals._portalid_.Index>(id), TypeModalSize.Large)
                },
                new RestApiOptionSeparator(request),
                new RestApiOptionDelete(request)
                {
                    PrimaryAction = new ActionModal("modal-form", Uri<global::KleeneStar.Core.WWW.Settings.Portals._portalid_.Delete.Index>(id))
                }
            ];

            return [.. options.Select(x => x.ToJson())];
        }
    }
}
