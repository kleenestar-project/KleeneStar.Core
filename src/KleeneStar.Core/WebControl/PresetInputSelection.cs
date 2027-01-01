using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// A searchable selection (<see cref="ControlFormItemInputSelection"/>) rendered with a preset
    /// value, for a form that is not filled by a load.
    /// </summary>
    /// <param name="id">The id of the input, which is its name as well.</param>
    /// <param name="value">The preset value: the id of an item.</param>
    public sealed class PresetInputSelection(string id, string value) : ControlFormItemInputSelection(id)
    {
        /// <summary>
        /// Renders the selection with the preset value.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            renderContext.SetValue(this, new ControlFormInputValueString(value));

            return base.Render(renderContext, visualTree);
        }
    }
}
