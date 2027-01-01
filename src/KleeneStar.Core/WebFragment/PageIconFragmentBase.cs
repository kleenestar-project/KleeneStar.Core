using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment
{
    /// <summary>
    /// Names the icon of a page in a meta tag of its head, so a dialog that loads the page shows
    /// that icon in front of its title when the button that opened it has none
    /// (<see cref="WebInclude.IncludeModalIconScript"/>).
    /// </summary>
    /// <remarks>
    /// A fragment is registered per application, so the core and the portal each derive a sealed
    /// class. The fragment renders nothing into its section; it only writes the head.
    /// </remarks>
    public abstract class PageIconFragmentBase : FragmentControlPanel
    {
        /// <summary>
        /// The name of the meta tag carrying the css classes of a page's icon. It has to match
        /// the name the script reads.
        /// </summary>
        public const string MetaName = "kleenestar.page.icon";

        /// <summary>
        /// The name of the meta tag carrying the address of a page's icon when it is a picture.
        /// It has to match the name the script reads.
        /// </summary>
        public const string ImageMetaName = "kleenestar.page.icon.image";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        protected PageIconFragmentBase(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Returns the icon of the page, which is the one it declares
        /// (<c>[WebIcon&lt;T&gt;]</c>).
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <returns>The icon, or <c>null</c> when the page has none.</returns>
        protected virtual IIcon GetIcon(IRenderControlContext renderContext)
        {
            return renderContext?.PageContext?.PageIcon;
        }

        /// <summary>
        /// Writes the meta tag of the page's icon and renders nothing. A page without an icon
        /// writes no tag.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns><c>null</c>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            switch (GetIcon(renderContext))
            {
                case Icon icon when !string.IsNullOrWhiteSpace(icon.Class):
                    visualTree?.AddMeta(MetaName, icon.Class);
                    break;
                case ImageIcon image when image.Uri is not null:
                    visualTree?.AddMeta(ImageMetaName, image.Uri.ToString());
                    break;
            }

            return null;
        }
    }
}
