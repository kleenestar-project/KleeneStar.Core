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
    /// Removes an organization; administrators only.
    /// </summary>
    [Title("kleenestar.core:organization.title")]
    [Cache]
    public sealed class Delete : IRestApi
    {
        /// <summary>
        /// Answers the empty form.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            return JsonApi.EmptyForm();
        }

        /// <summary>
        /// Removes the organization.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Execute(IRequest request)
        {
            if (!AccountAuthorization.IsAdministrator(request))
            {
                return new ResponseForbidden();
            }

            var id = JsonApi.ParseId(JsonApi.Read<JsonApi.IdPayload>(request)?.Id);

            return id is { } known && CoreHub.OrganizationManager.Remove(known)
                ? JsonApi.Json(new { id = known, uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.Organizations.Index>()?.ToString() })
                : new ResponseNotFound();
        }

    }
}
