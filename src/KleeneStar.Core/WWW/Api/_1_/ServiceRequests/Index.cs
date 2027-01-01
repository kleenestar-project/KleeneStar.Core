using System.Text.Json;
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
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.ServiceRequests
{
    /// <summary>
    /// REST endpoint over the service requests, <c>/api/1/servicerequests</c> of the portal.
    /// <c>GET</c> lists what the caller maintains, or loads the form of one
    /// (<c>?id=&amp;mode=</c>); <c>POST</c> creates one, or changes the one its <c>id</c> names.
    /// </summary>
    [Title("kleenestar.core:api.servicerequests.title")]
    [Cache]
    public sealed class Index : IRestApi
    {
        private static IServicePortalManager _manager => CoreHub.ServicePortalManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Lists the service requests of the caller, or answers the load of a form.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var caller = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (!JsonApi.IsFormLoad(request))
            {
                return JsonApi.Json(_manager.GetServiceRequests(caller));
            }

            var id = JsonApi.ParseId(request.GetParameter("id")?.Value);

            if (id is null)
            {
                return JsonApi.Json(new { data = new { active = "active" } });
            }

            var item = _manager.GetServiceRequest(caller, id.Value);

            var copy = string.Equals(request.GetParameter("copy")?.Value, "true", StringComparison.OrdinalIgnoreCase);

            if (copy && item is not null)
            {
                var suffix = " " + I18N.Translate(request, "kleenestar.core:servicerequest.copy.suffix");

                item.Name = item.Name[..Math.Min(item.Name.Length, 64 - suffix.Length)] + suffix;
            }

            return item is null
                ? new ResponseNotFound()
                : JsonApi.Json(new
                {
                    data = new
                    {
                        id = copy ? string.Empty : item.Id.ToString(),
                        classId = item.ClassId,
                        portalIds = string.Join(";", item.PortalIds),
                        icon = item.Icon ?? string.Empty,
                        name = item.Name,
                        description = ProseText.ToDocument(item.Description) ?? string.Empty,
                        summary = item.Summary ?? string.Empty,
                        details = ProseText.ToDocument(item.Details) ?? string.Empty,
                        priority = item.Priority ?? string.Empty,
                        active = item.Active ? "active" : "archived"
                    }
                });
        }

        /// <summary>
        /// Creates or changes a service request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The stored record and the address of the list, or a refusal.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Save(IRequest request)
        {
            var payload = JsonApi.Read<Payload>(request);

            if (payload is null)
            {
                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:servicerequest.refused.name"));
            }

            return ServicePortalApi.Run(request, () =>
            {
                var saved = _manager.SaveServiceRequest(CoreHub.SessionManager.GetCurrentIdentityId(request), new ServiceRequest
                {
                    Id = JsonApi.ParseId(payload.Id) ?? Guid.Empty,
                    CopyOf = JsonApi.ParseId(payload.CopyOf),
                    ClassId = JsonApi.ParseId(payload.ClassId) ?? Guid.Empty,
                    PortalIds = [.. (payload.PortalIds ?? string.Empty)
                        .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => JsonApi.ParseId(x))
                        .OfType<Guid>()],
                    Icon = payload.Icon,
                    Name = payload.Name,
                    Description = payload.Description,
                    Summary = payload.Summary,
                    Details = payload.Details,
                    Priority = payload.Priority,
                    Active = !string.Equals(payload.Active, "archived", StringComparison.OrdinalIgnoreCase)
                });

                SaveForm(request, saved.Id, payload.Form);

                return JsonApi.Json(new
                {
                    id = saved.Id,
                    uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests.Index>()?.ToString()
                });
            });
        }

        /// <summary>
        /// Stores what the form editor of the dialog sent; nothing sent changes nothing.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="id">The service request.</param>
        /// <param name="form">The editor's value.</param>
        private static void SaveForm(IRequest request, Guid id, string form)
        {
            if (string.IsNullOrWhiteSpace(form)
                || JsonSerializer.Deserialize<FormPayload>(form, JsonSerializerOptions.Web) is not { } value)
            {
                return;
            }

            _manager.SaveServiceRequestForm(CoreHub.SessionManager.GetCurrentIdentityId(request), id, value.Description, value.Priority,
                [.. (value.Fields ?? []).Select(x => (x.Id, x.Mode, x.Value))]);
        }

        /// <summary>
        /// What the form editor sends.
        /// </summary>
        private sealed record FormPayload(string Description, string Priority, FormFieldPayload[] Fields);

        /// <summary>
        /// One field of the form editor.
        /// </summary>
        private sealed record FormFieldPayload(Guid Id, string Mode, string Value);

        /// <summary>
        /// The values of a service request as a form posts them.
        /// </summary>
        private sealed class Payload
        {
            public string Id { get; set; }
            public string CopyOf { get; set; }
            public string ClassId { get; set; }
            public string PortalIds { get; set; }

            /// <summary>
            /// Gets or sets the value of the form editor.
            /// </summary>
            public string Form { get; set; }
            public string Icon { get; set; }
            public string Name { get; set; }
            public string Description { get; set; }
            public string Summary { get; set; }
            public string Details { get; set; }
            public string Priority { get; set; }
            public string Active { get; set; }
        }
    }
}
