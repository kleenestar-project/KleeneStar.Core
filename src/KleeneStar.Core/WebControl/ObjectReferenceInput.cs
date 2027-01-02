using KleeneStar.Core.WebQuickfilter;
using System;
using System.Linq;
using System.Text.Json;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;
using FieldEntity = KleeneStar.Model.Entities.Field;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Selects objects from the current workspace or from the reference field's stored WQL filter.
    /// </summary>
    internal sealed class ObjectReferenceInput : ControlDataFormItemInputSelection
    {
        private readonly FieldEntity _field;

        /// <summary>
        /// Initializes the object selection using the field's presentation and cardinality.
        /// </summary>
        /// <param name="field">The effective field definition.</param>
        /// <param name="workspaceId">The current workspace identifier, or null to use the workspace of the field's class.</param>
        /// <param name="endpoint">The address of the service that offers the objects, or null for the one of the core.</param>
        public ObjectReferenceInput(FieldEntity field, Guid? workspaceId, Func<IUri> endpoint = null)
        {
            _field = field;
            Name = _ => field.Name;
            Label = _ => field.DisplayName ?? field.Name;
            Placeholder = _ => field.Placeholder;
            Help = _ => field.HelpText;
            Required = _ => field.Required;
            MultiSelect = _ => field.Cardinality == Model.Entities.FieldCardinality.Multiple;
            ServiceFactory = _ =>
            {
                if (endpoint is not null)
                {
                    return DataServiceDescriptor.QueryData(endpoint()?.ToString());
                }

                var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Objects.References>()?
                    .Add(new UriQuery("field", field.Id.ToString()));
                if (workspaceId.HasValue && string.IsNullOrWhiteSpace(field.Wql))
                {
                    uri = uri?.Add(new UriQuery("workspace", workspaceId.Value.ToString()));
                }

                return DataServiceDescriptor.QueryData(uri?.ToString());
            };
        }

        /// <summary>
        /// Adds the controller that preserves selected objects during searches and follows the fields the filter depends on.
        /// </summary>
        /// <param name="renderContext">The form rendering context.</param>
        /// <param name="visualTree">The visual tree containing the selection.</param>
        /// <returns>The rendered reference input.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var sources = ReferenceFilter.Sources(_field);

            return base.Render(renderContext, visualTree)
                .RemoveClass("wx-webapp-input-selection")
                .AddClass("wx-kleenestar-field-reference-selection")
                .AddUserAttribute("data-sources", sources.Count == 0
                    ? null
                    : JsonSerializer.Serialize(sources.ToDictionary(x => x.Name, ReferenceFilter.SourceParameter)));
        }

        /// <summary>
        /// Returns the display text of a readable target object.
        /// </summary>
        /// <param name="item">The target object.</param>
        /// <returns>The object key and summary.</returns>
        internal static string GetObjectLabel(ObjectEntity item)
        {
            return string.IsNullOrWhiteSpace(item.Summary) ? item.Key : $"{item.Key} · {item.Summary}";
        }
    }
}
