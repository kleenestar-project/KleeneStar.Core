using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// Renders the object WQL prompt with the current answer of the field configuration wizard.
    /// </summary>
    internal sealed class FieldReferenceWqlPrompt : ControlDataWqlPrompt
    {
        private readonly string _value;

        /// <summary>
        /// Initializes the prompt with the WQL filter supplied by the wizard.
        /// </summary>
        /// <param name="value">The stored filter or the user's current answer.</param>
        public FieldReferenceWqlPrompt(string value)
        {
            _value = value;
            Name = _ => nameof(Model.Entities.Field.Wql);
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Objects.Wql>()?.ToString());
        }

        /// <summary>
        /// Renders the initial answer with the prompt so a dynamically loaded step can restore it.
        /// </summary>
        /// <param name="renderContext">The context in which the prompt is rendered.</param>
        /// <param name="visualTree">The visual tree containing the prompt.</param>
        /// <returns>The rendered prompt.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree)
                .RemoveClass("wx-webapp-wql-prompt")
                .AddClass("wx-kleenestar-field-reference-wql")
                .AddUserAttribute("data-wql", _value);
        }
    }
}
