using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// A control that shows an element tree built elsewhere, so the tree need not be written out
    /// as markup to stand among controls.
    /// </summary>
    public sealed class ControlNode : Control
    {
        private readonly IHtmlNode _node;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="node">The tree.</param>
        /// <param name="id">The id of the control.</param>
        public ControlNode(IHtmlNode node, string id = null)
            : base(id)
        {
            _node = node;

            if (id is not null && node is HtmlElement element)
            {
                element.Id = id;
            }
        }

        /// <summary>
        /// Returns the tree.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The tree.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return _node;
        }
    }
}
