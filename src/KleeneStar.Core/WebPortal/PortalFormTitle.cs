using System;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// The title of a portal form. A dialog takes it onto its header bar; on a page of its own
    /// the form carries it, so such a page sets no headline. A dialog already shows the icon of
    /// the button or menu entry that opened it, so the title names an icon only where the
    /// opener has none, such as a card.
    /// </summary>
    public sealed class PortalFormTitle : ControlFormItem
    {
        private readonly IIcon _icon;
        private readonly string _text;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="icon">The icon, or <see langword="null"/> when the opener brings one.</param>
        /// <param name="text">The text or its resource key.</param>
        public PortalFormTitle(IIcon icon, string text)
            : base(null)
        {
            _icon = icon;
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

            if (_icon is null)
            {
                return new HtmlElementTextContentDiv(text) { Class = "wx-modal-header fs-5" };
            }

            var icon = new ControlIcon()
            {
                Icon = _ => _icon,
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.Two, PropertySpacing.Space.None, PropertySpacing.Space.None)
            }.Render(renderContext, visualTree);

            return new HtmlElementTextContentDiv(icon, text) { Class = "wx-modal-header fs-5" };
        }
    }
}
