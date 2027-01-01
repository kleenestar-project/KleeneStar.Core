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

namespace KleeneStar.Core.WWW.Api._1_.ServiceRequests
{
    /// <summary>
    /// What the table, the list and the quickfilter of the service requests share: the search,
    /// the quickfilters, the page of a request and the actions of its "..." menu.
    /// </summary>
    internal static class ServiceRequestListing
    {
        public const string ActiveFilter = "qf_active";
        public const string ArchivedFilter = "qf_archived";
        public const string ClassFilterPrefix = "qf_class_";
        public const string PortalFilterPrefix = "qf_portal_";

        private const int DefaultPageSize = 50;

        /// <summary>
        /// Returns the service requests the caller maintains.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The service requests; none for a caller who maintains none.</returns>
        public static IReadOnlyList<ServiceRequest> All(IRequest request)
        {
            var caller = CoreHub.SessionManager.GetCurrentIdentityId(request);

            return CoreHub.ServicePortalManager.GetServiceRequests(caller);
        }

        /// <summary>
        /// Narrows the service requests by the search text and the quickfilters. States are
        /// alternatives of each other, request types as well; the two narrow each other.
        /// </summary>
        /// <param name="items">The service requests.</param>
        /// <param name="search">The search text, matched against name, request type and description.</param>
        /// <param name="filters">The identifiers of the active quickfilters.</param>
        /// <returns>The matching service requests.</returns>
        public static IReadOnlyList<ServiceRequest> Narrow(IEnumerable<ServiceRequest> items, string search, IEnumerable<string> filters)
        {
            var chosen = (filters ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var active = chosen.Contains(ActiveFilter);
            var archived = chosen.Contains(ArchivedFilter);
            var classes = chosen
                .Where(x => x.StartsWith(ClassFilterPrefix, StringComparison.OrdinalIgnoreCase))
                .Select(x => Guid.TryParse(x[ClassFilterPrefix.Length..], out var id) ? id : Guid.Empty)
                .ToHashSet();

            var portals = chosen
                .Where(x => x.StartsWith(PortalFilterPrefix, StringComparison.OrdinalIgnoreCase))
                .Select(x => Guid.TryParse(x[PortalFilterPrefix.Length..], out var id) ? id : Guid.Empty)
                .ToHashSet();

            if (portals.Count > 0)
            {
                items = items.Where(x => x.PortalIds.Any(portals.Contains));
            }

            if (!string.IsNullOrWhiteSpace(search) && search != "null")
            {
                items = items.Where(x =>
                    Contains(x.Name, search) || Contains(x.RequestTypeName, search) || Contains(ProseText.ToPlainText(x.Description), search));
            }

            if (active != archived)
            {
                items = items.Where(x => x.Active == active);
            }

            if (classes.Count > 0)
            {
                items = items.Where(x => classes.Contains(x.ClassId));
            }

            return [.. items];
        }

        /// <summary>
        /// Returns the requested page of the matching service requests.
        /// </summary>
        /// <param name="request">The request, with the parameters q, f, p and l.</param>
        /// <returns>The page, its number and size, and the number of all matches.</returns>
        public static (IReadOnlyList<ServiceRequest> Items, int Page, int Size, int Total) Page(IRequest request)
        {
            var page = Math.Max(0, int.TryParse(request.GetParameter("p")?.Value, out var p) ? p : 0);
            var size = int.TryParse(request.GetParameter("l")?.Value, out var l) && l > 0 ? l : DefaultPageSize;
            var filters = request.GetParameter("f")?.Value?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            var matches = Narrow(All(request), request.GetParameter("q")?.Value, filters);

            return ([.. matches.Skip((int)Math.Min(int.MaxValue, (long)page * size)).Take(size)], page, size, matches.Count);
        }

        /// <summary>
        /// Returns the actions of the "..." menu of a service request: edit, copy and delete.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="id">The identifier of the service request.</param>
        /// <returns>The options.</returns>
        public static IReadOnlyList<Dictionary<string, object>> Options(IRequest request, Guid id)
        {
            var parameter = new TemplateIdParameter(id);
            var edit = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Index>()?.BindParameters(parameter);
            var copy = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Copy.Index>()?.BindParameters(parameter);
            var delete = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Delete.Index>()?.BindParameters(parameter);

            RestApiOption[] options =
            [
                new RestApiOptionEdit(request)
                {
                    PrimaryAction = new ActionModal("modal-form", edit, TypeModalSize.Large)
                },
                new RestApiOptionCustom(request)
                {
                    Text = I18N.Translate(request, "kleenestar.core:servicerequest.copy"),
                    Icon = new IconCopy(),
                    PrimaryAction = new ActionModal("modal-form", copy, TypeModalSize.Large)
                },
                new RestApiOptionSeparator(request),
                new RestApiOptionDelete(request)
                {
                    PrimaryAction = new ActionModal("modal-form", delete)
                }
            ];

            return [.. options.Select(x => x.ToJson())];
        }

        private static bool Contains(string value, string search)
        {
            return value?.Contains(search, StringComparison.OrdinalIgnoreCase) == true;
        }
    }
}
