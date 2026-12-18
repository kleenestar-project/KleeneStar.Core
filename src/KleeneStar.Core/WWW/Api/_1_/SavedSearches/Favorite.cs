using KleeneStar.Core.WebRestApi;
using System;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.SavedSearches
{
    /// <summary>
    /// Marks a saved search as a favorite or removes the mark: the favorite toggle of the search menu in the header
    /// posts <c>{ id, favorite }</c> here. The favorite is the search's own mark
    /// (<see cref="WebManager.ISavedSearchManager.SetFavorite"/>), so only its owner sets it.
    /// </summary>
    /// <remarks>
    /// Nobody signed in has no favorites (403); a search that is not the caller's own is answered as
    /// unknown (404), as the menu offers a favorite mark on the caller's own searches only.
    /// </remarks>
    [Title("kleenestar.core:search.favorite.label")]
    public sealed class Favorite : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Favorite()
        {
        }

        /// <summary>
        /// Stores the favorite mark of a saved search.
        /// </summary>
        /// <param name="request">The request, carrying <c>{ id, favorite }</c>.</param>
        /// <returns>The stored state, 400 without a search id, 403 for nobody, 404 for a search that is not the caller's.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Update(IRequest request)
        {
            if (CoreHub.SessionManager.GetCurrentIdentityId(request) == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var payload = JsonApi.Read<JsonApi.FavoritePayload>(request);

            if (JsonApi.ParseId(payload?.Id) is not Guid id)
            {
                return new ResponseBadRequest();
            }

            var savedSearch = CoreHub.SavedSearchManager.GetSavedSearch(id);

            if (!SavedSearchAuthorization.IsOwner(savedSearch, request))
            {
                return new ResponseNotFound();
            }

            CoreHub.SavedSearchManager.SetFavorite(savedSearch.Id, payload.Favorite);

            return JsonApi.Json(new { id = savedSearch.Id, favorite = payload.Favorite });
        }
    }
}
