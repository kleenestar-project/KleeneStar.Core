using KleeneStar.Core.WebRestApi;
using System;
using System.Linq;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Objects
{
    /// <summary>
    /// Marks an object as a favorite for the caller or removes the mark: the favorite toggles of the per-kind menus in
    /// the header (documents, blogs, issues, assets) post <c>{ id, favorite }</c> here. The mark is the
    /// caller's favorite (<see cref="WebManager.IObjectManager.SetFavorite"/>), the same mark the
    /// favorite entry of an object page toggles and the <i>Favorites</i> quickfilter reads.
    /// </summary>
    /// <remarks>
    /// Nobody signed in has no favorites (403); an object the caller may not read - its workspace,
    /// its class or its security level refuses it - is answered as unknown (404), so the answer
    /// tells nothing about it.
    /// </remarks>
    [Title("kleenestar.core:object.favorite.label")]
    public sealed class Favorite : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Favorite()
        {
        }

        /// <summary>
        /// Stores the favorite mark of an object.
        /// </summary>
        /// <param name="request">The request, carrying <c>{ id, favorite }</c>.</param>
        /// <returns>The stored state, 400 without an object id, 403 for nobody, 404 for an object the caller cannot read.</returns>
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

            // read through the object manager, so the security level is judged as well
            var @object = CoreHub.ObjectManager
                .GetObjects(WebPermission.ContentVisibility.Restrict(new Query<Model.Entities.Object>().WhereEquals(x => x.Id, id)))
                .FirstOrDefault();

            if (@object is null)
            {
                return new ResponseNotFound();
            }

            CoreHub.ObjectManager.SetFavorite(identityId, @object.Id, payload.Favorite);

            return JsonApi.Json(new { id = @object.Id, favorite = payload.Favorite });
        }
    }
}
