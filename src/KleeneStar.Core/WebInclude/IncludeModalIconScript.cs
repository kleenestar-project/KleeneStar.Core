using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// The script that gives a dialog the icon of the page it loaded when the button that
    /// opened it lent none.
    /// </summary>
    /// <remarks>
    /// A dialog shows the icon of its opener in front of its title. An opener without an icon -
    /// the header's create button, for one - left the shared form dialog with the generic dialog
    /// glyph, although the page loaded into it declares its own icon. The page names that icon
    /// in its head (<see cref="WebFragment.PageIconFragment"/>); once the dialog has loaded the
    /// page, the script lends the dialog that icon for the opening. A dialog authored with an
    /// icon, or opened by a button with one, keeps what it has.
    /// </remarks>
    [Asset("/assets/js/kleenestar.core.modal.icon.js")]
    public sealed class IncludeModalIconScript : IInclude
    {
    }
}
