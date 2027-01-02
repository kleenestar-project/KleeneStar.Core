using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WWW.Api._1_.Organizations
{
    /// <summary>
    /// Loads and saves one organization; administrators only.
    /// </summary>
    [Title("kleenestar.core:organization.title")]
    [Cache]
    public sealed class Index : IRestApi
    {
        /// <summary>
        /// Answers the form.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            if (!AccountAuthorization.IsAdministrator(request))
            {
                return new ResponseForbidden();
            }

            var id = JsonApi.ParseId(request.GetParameter("id")?.Value);
            if (id is null)
            {
                return JsonApi.EmptyForm();
            }

            var item = CoreHub.OrganizationManager.GetOrganizations().FirstOrDefault(x => x.Id == id);

            return item is null
                ? new ResponseNotFound()
                : JsonApi.Json(new
                {
                    data = new
                    {
                        id = item.Id,
                        name = item.Name,
                        parentId = item.ParentId?.ToString() ?? string.Empty,
                        description = ProseText.ToDocument(item.Description) ?? string.Empty,
                        tenantIds = string.Join(";", item.TenantIds),
                        groupIds = string.Join(";", item.GroupIds),
                        identityIds = string.Join(";", item.IdentityIds),
                        headIds = string.Join(";", item.Responsibilities.Where(x => OrganizationBlocks.IsHead(x.Function)).SelectMany(x => x.GroupIds.Concat(x.IdentityIds))),
                        responsibilities = OrganizationBlocks.ToTree(item),
                        codes = string.Join("\n", item.Codes)
                    }
                });
        }

        /// <summary>
        /// Creates or changes an organization.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Save(IRequest request)
        {
            if (!AccountAuthorization.IsAdministrator(request))
            {
                return new ResponseForbidden();
            }

            var payload = JsonApi.Read<Dictionary<string, JsonElement>>(request) ?? [];

            string Value(string key) => payload.TryGetValue(key, out var value) ? PortalFields.Text(value) : null;
            List<Guid> Ids(string key) => [.. (Value(key) ?? string.Empty)
                .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select(x => Guid.TryParse(x, out var id) ? id : Guid.Empty)
                .Where(x => x != Guid.Empty)
                .Distinct()];

            var all = CoreHub.OrganizationManager.GetOrganizations();
            var existing = all.FirstOrDefault(x => x.Id == JsonApi.ParseId(Value("id")));
            var name = Value("name")?.Trim();

            if (string.IsNullOrEmpty(name) || name.Length > 64
                || all.Any(x => x.Id != existing?.Id && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:organization.name.invalid"));
            }

            var parentId = JsonApi.ParseId(Value("parentId"));

            if (parentId is Guid chosen
                && (all.All(x => x.Id != chosen)
                    || (existing is not null && (chosen == existing.Id
                        || CoreHub.OrganizationManager.GetDescendantsOf(existing.Id).Any(x => x.Id == chosen)))))
            {
                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:organization.parent.invalid"));
            }

            // who is responsible decides about approvals, so a body that does not speak of it
            // leaves it as it is
            var head = payload.ContainsKey("headIds")
                ? OrganizationBlocks.Carried(OrganizationResponsibility.Head, Ids("headIds"))
                : existing?.Responsibilities.FirstOrDefault(x => OrganizationBlocks.IsHead(x.Function));
            var responsibilities = existing?.Responsibilities.Where(x => !OrganizationBlocks.IsHead(x.Function)).ToList() ?? [];

            if (payload.ContainsKey("responsibilities"))
            {
                responsibilities = OrganizationBlocks.Read(Value("responsibilities"), x => I18N.Translate(request, x), out var problem);

                if (problem is not null)
                {
                    return JsonApi.Refuse(problem);
                }
            }

            var codes = payload.ContainsKey("codes")
                ? [.. (Value("codes") ?? string.Empty).Split(['\r', '\n'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase)]
                : existing?.Codes ?? [];

            // what an object names has to mean one organization
            var taken = all
                .Where(x => x.Id != existing?.Id)
                .SelectMany(x => x.Codes.Append(x.Name))
                .Intersect(codes.Append(name), StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();

            if (taken is not null)
            {
                return JsonApi.Refuse(string.Format(I18N.Translate(request, "kleenestar.core:organization.codes.taken"), taken));
            }

            var item = existing ?? new Model.Entities.Organization();
            item.Responsibilities = head is null ? responsibilities : [head, .. responsibilities];
            item.Codes = codes;
            item.ParentId = parentId;
            item.Name = name;
            item.Description = ProseText.ForStorage(Value("description"));
            item.TenantIds = Ids("tenantIds");
            item.GroupIds = Ids("groupIds");
            item.IdentityIds = Ids("identityIds");

            if (existing is null)
            {
                CoreHub.OrganizationManager.Add(item);
            }
            else
            {
                CoreHub.OrganizationManager.Update(item);
            }

            return JsonApi.Json(new
            {
                id = item.Id,
                uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.Organizations.Index>()?.ToString()
            });
        }

    }
}
