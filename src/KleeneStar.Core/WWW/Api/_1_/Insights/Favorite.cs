using KleeneStar.Core.WebRestApi;
using System;
using System.Linq;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.Insights
{
    /// <summary>
    /// Marks an insight as a favorite for the caller or removes the mark: the favorite toggle of the insights menu in
    /// the header posts <c>{ id, favorite }</c> here (<see cref="WebManager.IInsightManager.SetFavorite"/>).
    /// </summary>
    /// <remarks>
    /// Nobody signed in has no favorites (403); an insight the caller may not read is answered as
    /// unknown (404), so the answer tells nothing about it.
    /// </remarks>
    [Title("kleenestar.core:insight.favorite.label")]
    public sealed class Favorite : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Favorite()
        {
        }

        /// <summary>
        /// Stores the favorite mark of an insight.
        /// </summary>
        /// <param name="request">The request, carrying <c>{ id, favorite }</c>.</param>
        /// <returns>The stored state, 400 without an insight id, 403 for nobody, 404 for an insight the caller cannot read.</returns>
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

            var insight = CoreHub.InsightManager
                .GetInsights(WebPermission.ContentVisibility.Restrict(new Query<Model.Entities.Insight>().WhereEquals(x => x.Id, id)))
                .FirstOrDefault();

            if (insight is null || !CoreHub.InsightManager.SetFavorite(identityId, insight.Id, payload.Favorite))
            {
                return new ResponseNotFound();
            }

            return JsonApi.Json(new { id = insight.Id, favorite = payload.Favorite });
        }
    }
}
