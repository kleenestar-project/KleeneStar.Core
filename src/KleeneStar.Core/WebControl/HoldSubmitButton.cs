using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The button that submits a deletion: it has to be held down, or pressed twice by keyboard,
    /// before the form is sent (the framework's hold button as the button of a form).
    /// </summary>
    public sealed class HoldSubmitButton : ControlFormItemButtonSubmit
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        public HoldSubmitButton(string id = null)
            : base(id)
        {
            Text = _ => "webexpress.webui:delete.label";
            Icon = _ => new IconTrash();
            Color = _ => new PropertyColorButton(TypeColorButton.Danger);
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var html = base.Render(renderContext, visualTree);

            if (html is HtmlElement button)
            {
                button.Class = Css.Concatenate("wx-webui-button-hold", button.Class);

                // a refused deletion leaves the dialog open, so the button has to work again
                button.AddUserAttribute("data-repeatable", "true");
            }

            return html;
        }
    }
}
