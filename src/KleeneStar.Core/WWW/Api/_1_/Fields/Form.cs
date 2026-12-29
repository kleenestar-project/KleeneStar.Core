using KleeneStar.Core.WebFragment.Field;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WWW.Api._1_.Fields
{
    /// <summary>
    /// Renders field configuration from the current wizard answers without saving changes.
    /// </summary>
    [Cache]
    public sealed class Form : IRestApi
    {
        /// <summary>
        /// Renders the configuration controls for the currently selected field type.
        /// </summary>
        /// <param name="request">The request carrying the wizard answers.</param>
        /// <returns>The rendered controls, or an authorization or validation refusal.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Load(IRequest request)
        {
            var payload = ReadPayload(request);
            var field = Guid.TryParse(request.GetParameter("id")?.Value, out var id)
                ? CoreHub.FieldManager.GetField(id) : null;
            var classId = field?.ClassId ?? (payload.TryGetValue("ClassId", out var owner)
                && Guid.TryParse(Text(owner), out var parsed) ? parsed : Guid.Empty);
            if (classId == Guid.Empty || !ContentAuthorization.MayAdminister(classId, request))
            {
                return new ResponseForbidden();
            }

            var type = field?.FieldType ?? Model.Entities.FieldType.Text;
            if (payload.TryGetValue("FieldType", out var selected))
            {
                if (!Guid.TryParse(Text(selected), out var typeId)
                    || !Enum.GetValues<Model.Entities.FieldType>().Any(value => value.Id() == typeId))
                {
                    return new ResponseBadRequest();
                }
                type = Enum.GetValues<Model.Entities.FieldType>().First(value => value.Id() == typeId);
            }

            FormPartIds.Begin(1);

            var controls = new FieldConfigureFormFragment(null) { WorkflowClassId = classId };
            var context = new RenderControlFormContext(null, null, request as Request, null);
            var stored = field ?? new Model.Entities.Field();
            var wql = payload.TryGetValue(nameof(Model.Entities.Field.Wql), out var filter) ? Text(filter) : stored.Wql;
            var parents = payload.TryGetValue(nameof(Model.Entities.Field.OptionParents), out var hierarchy) ? Text(hierarchy) : stored.OptionParents;
            var levels = payload.TryGetValue(nameof(Model.Entities.Field.ReferenceLevels), out var configuration) ? Text(configuration) : stored.ReferenceLevels;
            var legacyUnlimited = stored.Cardinality == FieldCardinality.Multiple && stored.CardinalityMax <= 1;
            IControlFormItemInput[] inputs = [controls.CardinalityMin, controls.CardinalityUnlimited,
                controls.CardinalityMax, controls.RegexPattern, controls.Options,
                controls.WorkflowSelection, controls.DefaultPrioritySelection, controls.SelectedPriorities];
            foreach (var input in inputs)
            {
                var name = input.Name(context);
                var storedValue = typeof(Model.Entities.Field).GetProperty(name)?.GetValue(stored);
                if (legacyUnlimited && name == nameof(Model.Entities.Field.CardinalityUnlimited))
                {
                    storedValue = true;
                }
                var value = payload.TryGetValue(name, out var answer)
                    ? Text(answer)
                    : Text(JsonSerializer.SerializeToElement(storedValue));
                IControlFormInputValue initial = input switch
                {
                    ControlFormItemInputCheck => new ControlFormInputValueBool(bool.TryParse(value, out var flag) && flag),
                    ControlFormItemInputTag => new ControlFormInputValueStringList(value),
                    _ => new ControlFormInputValueString(value)
                };
                context.SetValue(input, initial);
            }

            var group = new ControlFormItemGroupVertical();
            foreach (var item in controls.BuildItems(type, wql, parents, levels))
            {
                group.Items.Add(item);
            }
            return new ResponseOK { Content = group.Render(context, null)?.ToString() ?? string.Empty }
                .AddHeaderContentType("text/html; charset=utf-8");
        }

        /// <summary>
        /// Reads the posted wizard payload.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The payload keyed ignoring case; empty when the body is absent or malformed.</returns>
        private static Dictionary<string, JsonElement> ReadPayload(IRequest request)
        {
            var content = (request as Request)?.Content;
            var result = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);

            if (content is null || content.Length == 0)
            {
                return result;
            }

            try
            {
                foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(Encoding.UTF8.GetString(content)) ?? [])
                {
                    result[key] = value;
                }
            }
            catch (JsonException)
            {
                // a malformed payload renders the step from the stored presets
            }

            return result;
        }

        /// <summary>
        /// Reads a payload value as text; a list is joined by semicolons, as a multiple choice
        /// submits it.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The text; empty for null.</returns>
        private static string Text(JsonElement value)
        {
            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
                JsonValueKind.Array => string.Join(";", value.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString() : x.GetRawText())),
                _ => value.GetRawText()
            };
        }
    }
}
