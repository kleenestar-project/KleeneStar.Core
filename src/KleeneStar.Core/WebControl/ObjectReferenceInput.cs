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
    /// Selects objects offered by the reference field's stored WQL filter.
    /// </summary>
    internal sealed class ObjectReferenceInput : ControlDataFormItemInputSelection
    {
        /// <summary>
        /// Initializes the object selection using the field's presentation and cardinality.
        /// </summary>
        /// <param name="field">The effective field definition.</param>
        public ObjectReferenceInput(FieldEntity field)
        {
            Name = _ => field.Name;
            Label = _ => field.DisplayName ?? field.Name;
            Placeholder = _ => field.Placeholder;
            Help = _ => field.HelpText;
            Required = _ => field.Required;
            MultiSelect = _ => field.Cardinality == Model.Entities.FieldCardinality.Multiple;
            ServiceFactory = _ => DataServiceDescriptor.QueryData(
                CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Objects.References>()?
                    .Add(new UriQuery("field", field.Id.ToString())).ToString());
        }

        /// <summary>
        /// Adds the controller that preserves selected objects during searches.
        /// </summary>
        /// <param name="renderContext">The form rendering context.</param>
        /// <param name="visualTree">The visual tree containing the selection.</param>
        /// <returns>The rendered reference input.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree)
                .RemoveClass("wx-webapp-input-selection")
                .AddClass("wx-kleenestar-field-reference-selection");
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
