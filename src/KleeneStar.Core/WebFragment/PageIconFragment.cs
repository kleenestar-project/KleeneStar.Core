using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment
{
    /// <summary>
    /// Names the icon a page declares (<c>[WebIcon&lt;T&gt;]</c>) in a meta tag of its head, so
    /// a dialog that loads the page shows that icon in front of its title when the button that
    /// opened it has none (<see cref="WebInclude.IncludeModalIconScript"/>).
    /// </summary>
    /// <remarks>
    /// A dialog shows the icon of its opener. The form dialog every add, edit and delete loads
    /// its page into is authored without one, and some openers carry no icon either - the
    /// header's create button is text only - so such a dialog fell back to the generic dialog
    /// glyph of the style sheet, although the page it shows declares an icon of its own. The
    /// fragment renders nothing into its section; it only writes the head.
    /// </remarks>
    [Section<SectionBodyPreferences>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeAdmin>]
    [Cache]
    public sealed class PageIconFragment : FragmentControlPanel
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
        public PageIconFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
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
            switch (renderContext?.PageContext?.PageIcon)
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
