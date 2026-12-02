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
    /// Stars an object for the caller or takes its star away: the stars of the per-kind menus in
    /// the header (documents, blogs, issues, assets) post <c>{ id, starred }</c> here. A star is the
    /// caller's favorite (<see cref="WebManager.IObjectManager.SetFavorite"/>), the same mark the
    /// favorite entry of an object page toggles and the <i>Starred</i> quickfilter reads.
    /// </summary>
    /// <remarks>
    /// Nobody signed in has no favorites (403); an object the caller may not read - its workspace,
    /// its class or its security level refuses it - is answered as unknown (404), so the answer
    /// tells nothing about it.
    /// </remarks>
    [Title("kleenestar.core:object.star.label")]
    public sealed class Star : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Star()
        {
        }

        /// <summary>
        /// Stores the star of an object.
        /// </summary>
        /// <param name="request">The request, carrying <c>{ id, starred }</c>.</param>
        /// <returns>The stored state, 400 without an object id, 403 for nobody, 404 for an object the caller cannot read.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Update(IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var payload = JsonApi.Read<JsonApi.StarPayload>(request);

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

            CoreHub.ObjectManager.SetFavorite(identityId, @object.Id, payload.Starred);

            return JsonApi.Json(new { id = @object.Id, starred = payload.Starred });
        }
    }
}
