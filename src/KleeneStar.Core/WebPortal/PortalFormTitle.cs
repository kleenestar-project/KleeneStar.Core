using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// The title of a portal form. A dialog takes it onto its header bar; on a page of its own
    /// the form carries it, so such a page sets no headline. The title is text only: the dialog
    /// shows the icon of its opener or of the page it loads
    /// (<see cref="WebFragment.PageIconFragmentBase"/>), and one in the title would stand beside it.
    /// </summary>
    public sealed class PortalFormTitle : ControlFormItem
    {
        private readonly string _text;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="text">The text or its resource key.</param>
        public PortalFormTitle(string text)
            : base(null)
        {
            _text = text;
        }

        /// <summary>
        /// Initializes the form item, which holds no value.
        /// </summary>
        /// <param name="renderContext">The context of the form.</param>
        public override void Initialize(IRenderControlFormContext renderContext)
        {
        }

        /// <summary>
        /// Renders the title as the header section a dialog lifts.
        /// </summary>
        /// <param name="renderContext">The context of the form.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The node.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var text = new HtmlText(I18N.Translate(renderContext.Request?.Culture, _text));

            return new HtmlElementTextContentDiv(text) { Class = "wx-modal-header fs-5" };
        }
    }
}
