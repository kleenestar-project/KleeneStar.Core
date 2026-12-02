using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Fields
{
    /// <summary>
    /// Reads and saves inherited field presentation settings for one derived class.
    /// </summary>
    public sealed class Overrides : IRestApi
    {
        /// <summary>
        /// Loads local switches and their effective field values for the wizard.
        /// </summary>
        /// <param name="request">The request naming the class and field.</param>
        /// <returns>The wizard data or an authorization refusal.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            var refusal = Authorize(request, out var classId, out var field);
            if (refusal is not null) { return refusal; }
            var local = CoreHub.FieldManager.GetOverrides([classId]).SingleOrDefault(x => x.FieldId == field.Id);
            var effective = ClassFields.All(classId).Single(x => x.Id == field.Id);
            return JsonApi.Json(new { data = new
            {
                OverrideLabel = local?.Label is not null,
                Label = effective.DisplayName ?? effective.Name,
                OverrideRequired = local?.Required is not null,
                Required = effective.Required,
                OverrideHelp = local?.HelpText is not null,
                HelpText = effective.HelpText ?? ""
            }});
        }

        /// <summary>
        /// Saves only explicitly overridden properties and resets all others to inheritance.
        /// </summary>
        /// <param name="request">The request carrying wizard answers.</param>
        /// <returns>The save result or a refusal.</returns>
        [Method(RequestMethod.PUT)]
        public IResponse Update(IRequest request)
        {
            var refusal = Authorize(request, out var classId, out var field);
            if (refusal is not null) { return refusal; }
            var payload = JsonApi.Read<Answers>(request);
            if (payload is null) { return new ResponseBadRequest(); }
            if (payload.OverrideLabel && (string.IsNullOrWhiteSpace(payload.Label) || payload.Label.Trim().Length > 64))
            {
                return JsonApi.Refuse("The field label must contain between 1 and 64 characters.");
            }
            CoreHub.FieldManager.SaveOverride(new FieldOverride
            {
                ClassId = classId,
                FieldId = field.Id,
                Label = payload.OverrideLabel ? payload.Label.Trim() : null,
                Required = payload.OverrideRequired ? payload.Required : null,
                HelpText = payload.OverrideHelp ? payload.HelpText ?? "" : null
            });
            return JsonApi.Json(new { data = new { updated = true } });
        }

        /// <summary>
        /// Verifies class administration and that the field belongs to an ancestor.
        /// </summary>
        /// <param name="request">The current request.</param>
        /// <param name="classId">The class receiving the local values.</param>
        /// <param name="field">The canonical inherited field.</param>
        /// <returns>A refusal, or null when the request is authorized.</returns>
        private static IResponse Authorize(IRequest request, out Guid classId, out Model.Entities.Field field)
        {
            Guid.TryParse(request.GetParameter("target")?.Value, out classId);
            field = Guid.TryParse(request.GetParameter("id")?.Value, out var fieldId)
                ? CoreHub.FieldManager.GetField(fieldId) : null;
            if (!ContentAuthorization.MayAdminister(classId, request)) { return new ResponseForbidden(); }
            if (field is null || field.ClassId == classId
                || !ClassStructureScope.Resolve(classId, CoreHub.ClassManager.GetClass).ContainsKey(field.ClassId))
            {
                return new ResponseNotFound();
            }
            return null;
        }

        /// <summary>
        /// Contains the editable values and explicit inheritance switches.
        /// </summary>
        public sealed class Answers
        {
            /// <summary>
            /// Gets or sets whether the label is local.
            /// </summary>
            public bool OverrideLabel { get; set; }
            /// <summary>
            /// Gets or sets the local label.
            /// </summary>
            public string Label { get; set; }
            /// <summary>
            /// Gets or sets whether the required flag is local.
            /// </summary>
            public bool OverrideRequired { get; set; }
            /// <summary>
            /// Gets or sets the local required flag.
            /// </summary>
            public bool Required { get; set; }
            /// <summary>
            /// Gets or sets whether the help text is local.
            /// </summary>
            public bool OverrideHelp { get; set; }
            /// <summary>
            /// Gets or sets the local help text.
            /// </summary>
            public string HelpText { get; set; }
        }
    }
}
