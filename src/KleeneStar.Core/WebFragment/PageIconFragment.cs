using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;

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
    /// glyph of the style sheet, although the page it shows declares an icon of its own.
    /// </remarks>
    [Section<SectionBodyPreferences>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeAdmin>]
    [Cache]
    public sealed class PageIconFragment : PageIconFragmentBase
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public PageIconFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }
    }
}
