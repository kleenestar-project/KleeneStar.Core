using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;

namespace KleeneStar.Core.WebInclude
{
    /// <summary>
    /// The script that paints the number of unread notifications onto the bell in the header.
    /// </summary>
    /// <remarks>
    /// The bell is WebExpress's (<c>ControlWebAppHeaderNotification</c>) and has no badge. The
    /// count is written by <see cref="WebFragment.Notification.NotificationBellLinkFragment"/>
    /// onto the entry that opens the notification center; the script copies it onto the bell's
    /// container, where the stylesheet draws it (kleenestar.css, <i>notification bell</i>). The
    /// include is not scoped: the bell is in the header of every page, and on a page without it
    /// (signed out) the script finds no entry and does nothing.
    /// </remarks>
    [Asset("/assets/js/kleenestar.core.notification.badge.js")]
    public sealed class IncludeNotificationBadgeScript : IInclude
    {
    }
}
