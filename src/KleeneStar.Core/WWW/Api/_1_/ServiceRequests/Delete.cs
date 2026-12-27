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
    /// Removes a service request, <c>POST /api/1/servicerequests/delete</c> with an <c>id</c>.
    /// </summary>
    [Title("kleenestar.core:api.servicerequests.title")]
    [Cache]
    public sealed class Delete : IRestApi
    {
        private static IServicePortalManager _manager => CoreHub.ServicePortalManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Delete()
        {
        }

        /// <summary>
        /// Answers the load of the confirmation form.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The empty form.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            return JsonApi.EmptyForm();
        }

        /// <summary>
        /// Removes the service request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The address of the list, or a refusal.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Execute(IRequest request)
        {
            var id = JsonApi.ParseId(JsonApi.Read<JsonApi.IdPayload>(request)?.Id);

            return ServicePortalApi.Run(request, () =>
                id is { } known && _manager.DeleteServiceRequest(CoreHub.SessionManager.GetCurrentIdentityId(request), known)
                    ? JsonApi.Json(new { id = known, uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests.Index>()?.ToString() })
                    : new ResponseNotFound());
        }
    }
}
