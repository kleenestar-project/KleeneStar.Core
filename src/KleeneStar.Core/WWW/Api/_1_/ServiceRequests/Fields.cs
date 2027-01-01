using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System.Linq;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.ServiceRequests
{
    /// <summary>
    /// The fields the form editor of a service request offers.
    /// </summary>
    [Title("kleenestar.core:api.servicerequests.title")]
    [Cache]
    public sealed class Fields : IRestApi
    {
        private static IServicePortalManager _manager => CoreHub.ServicePortalManager;

        /// <summary>
        /// Returns the fields of a request type with the settings of a service request.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The fields, the listed ones first.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var caller = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var classId = JsonApi.ParseId(request.GetParameter("classId")?.Value);
            var definition = classId is { } known
                ? _manager.GetRequestFormCatalog(caller, known, JsonApi.ParseId(request.GetParameter("id")?.Value))
                : null;

            return definition is null
                ? new ResponseNotFound()
                : JsonApi.Json(new
                {
                    descriptionMode = definition.DescriptionMode,
                    priorityMode = definition.PriorityMode,
                    fields = definition.Fields.Select(x => new
                    {
                        id = x.Field.Id,
                        label = x.Field.DisplayName ?? x.Field.Name,
                        type = x.Field.FieldType.ToString(),
                        options = x.Field.Options ?? [],
                        multiple = x.Field.Cardinality == FieldCardinality.Multiple,
                        listed = x.Mode != PortalFieldSetting.Hidden || x.Value is not null,
                        mode = x.Mode,
                        value = x.Value ?? string.Empty
                    })
                });
        }
    }
}
