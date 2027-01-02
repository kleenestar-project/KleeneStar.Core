using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPortal;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebIndex.Queries;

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
                        choices = x.Field.FieldType == FieldType.Reference ? Choices(definition, x) : null,
                        multiple = x.Field.Cardinality == FieldCardinality.Multiple,
                        listed = x.Mode != PortalFieldSetting.Hidden || x.Value is not null,
                        mode = x.Mode,
                        value = x.Value ?? string.Empty
                    })
                });
        }

        /// <summary>
        /// Returns the objects a reference field can be preset with: the one it is, and the first
        /// ones its filter selects with the other presets.
        /// </summary>
        /// <param name="definition">The form.</param>
        /// <param name="field">The reference field.</param>
        /// <returns>The objects by name.</returns>
        private static IEnumerable<object> Choices(RequestFormDefinition definition, RequestField field)
        {
            var preset = (ObjectFieldAttributes.ReferencedIds(field.Value) ?? []).ToArray();
            var offered = ReferenceFilter.Query(field.Field, source => definition.Fields.FirstOrDefault(x => x.Field.Id == source.Id)?.Value);

            return CoreHub.ObjectManager.GetObjects(new Query<Model.Entities.Object>().Where(x => preset.Contains(x.Id)))
                .Concat(offered is null ? [] : CoreHub.ObjectManager.GetObjects(offered.OrderByAsc(x => x.Summary).WithPaging(0, 200)))
                .DistinctBy(x => x.Id)
                .Select(x => new { value = x.Id.ToString(), text = x.Summary ?? x.Key });
        }
    }
}
