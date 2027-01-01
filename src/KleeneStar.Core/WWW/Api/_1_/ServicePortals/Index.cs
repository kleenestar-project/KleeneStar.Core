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
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.ServicePortals
{
    /// <summary>
    /// Loads and saves a portal.
    /// </summary>
    [Title("kleenestar.core:serviceportal.title")]
    [Cache]
    public sealed class Index : IRestApi
    {
        private static IServicePortalManager _manager => CoreHub.ServicePortalManager;

        /// <summary>
        /// Returns the values a form loads with.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The values.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var caller = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var id = JsonApi.ParseId(request.GetParameter("id")?.Value);

            if (id is null)
            {
                return JsonApi.Json(new { data = new { active = "active" } });
            }

            var item = _manager.MayManage(caller) ? _manager.GetServicePortals().FirstOrDefault(x => x.Id == id) : null;

            return item is null
                ? new ResponseNotFound()
                : JsonApi.Json(new
                {
                    data = new
                    {
                        id = item.Id,
                        name = item.Name,
                        icon = item.Icon?.Uri?.ToString() ?? string.Empty,
                        background = item.Background?.Uri?.ToString() ?? string.Empty,
                        description = ProseText.ToDocument(item.Description) ?? string.Empty,
                        tenantIds = string.Join(";", item.TenantIds),
                        groupIds = string.Join(";", item.GroupIds),
                        knowledgeClassIds = string.Join(";", item.KnowledgeClassIds ?? []),
                        active = item.Active ? "active" : "archived"
                    }
                });
        }

        /// <summary>
        /// Creates or changes a portal.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The address to go on with.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Save(IRequest request)
        {
            var payload = JsonApi.Read<Dictionary<string, JsonElement>>(request) ?? [];
            string Value(string key) => payload.TryGetValue(key, out var value) ? PortalFields.Text(value) : null;
            List<Guid> Ids(string key) => [.. (Value(key) ?? string.Empty)
                .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(x => Guid.TryParse(x, out var id) ? id : Guid.Empty)
                .Where(x => x != Guid.Empty)];

            return ServicePortalApi.Run(request, () =>
            {
                var saved = _manager.SavePortal(CoreHub.SessionManager.GetCurrentIdentityId(request), new ServicePortal
                {
                    Id = JsonApi.ParseId(Value("id")) ?? Guid.Empty,
                    Name = Value("name"),
                    Description = Value("description"),
                    Active = !string.Equals(Value("active"), "archived", StringComparison.OrdinalIgnoreCase),
                    TenantIds = Ids("tenantIds"),
                    GroupIds = Ids("groupIds"),
                    KnowledgeClassIds = Ids("knowledgeClassIds")
                }, Value("icon"), Value("background"));

                return JsonApi.Json(new
                {
                    id = saved.Id,
                    uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.Portals.Index>()?.ToString()
                });
            });
        }
    }
}
