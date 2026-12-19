using KleeneStar.Core.WebRestApi;
using System;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Workspaces
{
    /// <summary>
    /// Marks a workspace as a favorite for the caller or removes the mark: the favorite toggle of the workspace menu in
    /// the header posts <c>{ id, favorite }</c> here. The mark is the caller's favorite
    /// (<see cref="WebManager.IWorkspaceManager.SetFavorite"/>), the same mark the favorite page
    /// toggles.
    /// </summary>
    /// <remarks>
    /// Nobody signed in has no favorites (403); a workspace the caller may not read is answered as
    /// unknown (404), so the answer tells nothing about it.
    /// </remarks>
    [Title("kleenestar.core:workspace.favorite.label")]
    public sealed class Favorite : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Favorite()
        {
        }

        /// <summary>
        /// Stores the favorite mark of a workspace.
        /// </summary>
        /// <param name="request">The request, carrying <c>{ id, favorite }</c>.</param>
        /// <returns>The stored state, 400 without a workspace id, 403 for nobody, 404 for a workspace the caller cannot read.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Update(IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var payload = JsonApi.Read<JsonApi.FavoritePayload>(request);

            if (JsonApi.ParseId(payload?.Id) is not Guid id)
            {
                return new ResponseBadRequest();
            }

            var workspace = CoreHub.WorkspaceManager.GetWorkspace(id);

            if (workspace is null || !WebPermission.ContentVisibility.MayRead(workspace.Id))
            {
                return new ResponseNotFound();
            }

            CoreHub.WorkspaceManager.SetFavorite(identityId, workspace.Id, payload.Favorite);

            return JsonApi.Json(new { id = workspace.Id, favorite = payload.Favorite });
        }
    }
}
