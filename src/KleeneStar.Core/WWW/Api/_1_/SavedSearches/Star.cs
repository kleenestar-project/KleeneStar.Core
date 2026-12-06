using KleeneStar.Core.WebRestApi;
using System;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.SavedSearches
{
    /// <summary>
    /// Stars a saved search or takes its star away: the star of the search menu in the header
    /// posts <c>{ id, starred }</c> here. The star is the search's own mark
    /// (<see cref="WebManager.ISavedSearchManager.SetStarred"/>), so only its owner sets it.
    /// </summary>
    /// <remarks>
    /// Nobody signed in stars nothing (403); a search that is not the caller's own is answered as
    /// unknown (404), as the menu offers a star on the caller's own searches only.
    /// </remarks>
    [Title("kleenestar.core:search.star.label")]
    public sealed class Star : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Star()
        {
        }

        /// <summary>
        /// Stores the star of a saved search.
        /// </summary>
        /// <param name="request">The request, carrying <c>{ id, starred }</c>.</param>
        /// <returns>The stored state, 400 without a search id, 403 for nobody, 404 for a search that is not the caller's.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Update(IRequest request)
        {
            if (CoreHub.SessionManager.GetCurrentIdentityId(request) == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var payload = JsonApi.Read<JsonApi.StarPayload>(request);

            if (JsonApi.ParseId(payload?.Id) is not Guid id)
            {
                return new ResponseBadRequest();
            }

            var savedSearch = CoreHub.SavedSearchManager.GetSavedSearch(id);

            if (!SavedSearchAuthorization.IsOwner(savedSearch, request))
            {
                return new ResponseNotFound();
            }

            CoreHub.SavedSearchManager.SetStarred(savedSearch.Id, payload.Starred);

            return JsonApi.Json(new { id = savedSearch.Id, starred = payload.Starred });
        }
    }
}
