using System;
using System.Collections.Generic;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// A heading above a group of choices in a selection. The framework's script draws it, but
    /// its server controls offer no item for it.
    /// </summary>
    public sealed class SelectionHeader(string key) : IControlFormItemInputSelectionItem
    {
        /// <summary>
        /// Gets the id; a heading needs none.
        /// </summary>
        public string Id => null;

        /// <summary>
        /// Gets the text of the heading.
        /// </summary>
        public Func<IRenderControlContext, string> Text => _ => key;

        /// <summary>
        /// Gets the icon, which a heading has none of.
        /// </summary>
        public Func<IRenderControlContext, IIcon> Icon => _ => null;

        /// <summary>
        /// Gets or sets the image, which a heading has none of.
        /// </summary>
        public Func<IRenderControlContext, IUri> Image { get; set; } = _ => null;

        /// <summary>
        /// Gets the colour of a choice, which a heading is not.
        /// </summary>
        public Func<IRenderControlContext, TypeColorSelection> Color => _ => default;

        /// <summary>
        /// Gets a value that is never true: a heading is not chosen.
        /// </summary>
        public Func<IRenderControlContext, bool> Selected => _ => false;

        /// <summary>
        /// Gets a value saying that a heading cannot be chosen.
        /// </summary>
        public Func<IRenderControlContext, bool> Disabled => _ => true;

        /// <summary>
        /// Gets the content, which is the text alone.
        /// </summary>
        public Func<IRenderControlContext, IControl> Content => _ => null;

        /// <summary>
        /// Gets the choices a heading depends on, none.
        /// </summary>
        public Func<IRenderControlContext, IEnumerable<string>> Requires => _ => [];

        /// <summary>
        /// Renders the heading.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The markup the selection's script reads as a heading.</returns>
        public IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return new HtmlElementTextContentDiv(new HtmlText(I18N.Translate(renderContext, key)))
            {
                Class = "wx-selection-header"
            };
        }
    }
}
