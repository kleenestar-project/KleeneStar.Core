using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Workspaces
{
    /// <summary>
    /// The personal workspace of the caller (<see cref="PersonalWorkspaces"/>): read what it
    /// would be called, and create it.
    /// </summary>
    /// <remarks>
    /// The dialog of the avatar menu is a REST form: it loads the proposed key and name from the
    /// GET and follows the address the POST answers. Both act for the signed-in caller alone; a
    /// visitor is refused.
    /// </remarks>
    [Title("kleenestar.core:workspace.personal.label")]
    public sealed class Personal : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Personal()
        {
        }

        /// <summary>
        /// Answers the caller's personal workspace, or the key and name it would be created with.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>
        /// <c>{ key, name, exists, uri }</c>; 403 for a visitor.
        /// </returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var identity = identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId);

            if (identity is null)
            {
                return new ResponseForbidden();
            }

            if (PersonalWorkspaces.Of(identityId) is { } workspace)
            {
                return JsonApi.Json(new
                {
                    key = workspace.Key,
                    name = workspace.Name,
                    exists = true,
                    uri = PersonalWorkspaces.UriOf(workspace)?.ToString()
                });
            }

            return JsonApi.Json(new
            {
                key = PersonalWorkspaces.ProposeKey(identity.UserName),
                name = PersonalWorkspaces.ProposeName(identity),
                exists = false
            });
        }

        /// <summary>
        /// Creates the caller's personal workspace, or finds the one they have.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>
        /// <c>{ id, key, uri }</c> of the workspace; 403 for a visitor, a refusal for an account
        /// that cannot have one.
        /// </returns>
        [Method(RequestMethod.POST)]
        public IResponse Create(IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var workspace = PersonalWorkspaces.Create(identityId, request?.Culture);

            if (workspace is null)
            {
                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:workspace.personal.refused"));
            }

            return JsonApi.Json(new
            {
                id = workspace.Id,
                key = workspace.Key,
                uri = PersonalWorkspaces.UriOf(workspace)?.ToString()
            });
        }
    }
}
