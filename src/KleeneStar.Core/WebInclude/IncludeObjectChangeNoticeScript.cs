using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// The script that tells the reader of an open object page that another person changed the
    /// object meanwhile: one pinned notice per person, in WebExpress's popup notifications.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The refresh script (<see cref="IncludeObjectRefreshScript"/>) brings the page up to date
    /// when the data change channel announces a commit of its object, and flashes what changed.
    /// A flash is over in a second and says nothing about who changed the record; a reader
    /// working on the object has to know that someone else is working on it too. This script
    /// follows the same announcements, asks
    /// <see cref="WWW.Api._1_.Objects.Changes"/> who committed after the revision the page knows
    /// (<see cref="WebFragment.Object.ObjectRefreshFragment.RevisionMetaName"/>) and hands the
    /// answer to the popup notification control of the page through the message queue's local
    /// dispatch. The notices stay until the reader closes them; they belong to this page and are
    /// not stored on the server, so another page does not show them again.
    /// </para>
    /// <para>
    /// The include is not scoped, like the refresh script; on a page that names no object and
    /// no revision the script does nothing.
    /// </para>
    /// </remarks>
    [Asset("/assets/js/kleenestar.core.object.changes.js")]
    public sealed class IncludeObjectChangeNoticeScript : IInclude
    {
    }
}
