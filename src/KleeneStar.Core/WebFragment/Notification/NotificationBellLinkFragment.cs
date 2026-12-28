using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebMessageQueue;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Notification
{
    /// <summary>
    /// Shows the ten newest notifications in the header with a link to the notification center.
    /// </summary>
    /// <remarks>
    /// The bell itself belongs to WebExpress (<c>ControlWebAppHeaderNotification</c>). It
    /// renders only when at least one fragment is contributed to one of its sections, and it
    /// collects those fragments by type — one type yields one entry. The ten notifications are
    /// therefore emitted by this single fragment as a list of sibling nodes rather than by ten
    /// fragment classes, which is what <see cref="HtmlList"/> exists for: it writes its
    /// children one after another without a wrapping tag, so each one lands in the dropdown as
    /// its own item.
    ///
    /// The unread count rides in the trailing link's label and in its <c>data-unread</c>
    /// attribute. The bell has no badge of its own and no way to set one: the dropdown control
    /// copies the attribute onto the menu link it builds, and the badge script
    /// (<see cref="WebInclude.IncludeNotificationBadgeScript"/>) reads it from there and paints
    /// the count onto the bell. The trailing link stays pinned to the foot of the menu while the
    /// notifications above it scroll (kleenestar.css, <i>notification bell</i>), which is why it
    /// carries its own top border instead of following a divider that would scroll away.
    /// </remarks>
    [Section<SectionAppNotificationPrimary>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeAdmin>]
    // a caller who is not signed in has no notifications, and the header drops the bell with
    // its last entry
    [Condition<global::WebExpress.WebApp.WebCondition.ConditionLogin>]
    [Order(0)]
    public sealed class NotificationBellLinkFragment : FragmentControlDropdownItemLink
    {
        /// <summary>
        /// How many notifications the dropdown shows before it defers to the center. Ten fills
        /// the menu without turning it into the list it links to.
        /// </summary>
        private const int PreviewCount = 10;

        /// <summary>
        /// The id of the trailing entry that opens the center. The stylesheet pins it to the
        /// foot of the menu and the badge script finds the unread count on it, so both have to
        /// use the same id.
        /// </summary>
        public const string CenterItemId = "notification-center";

        /// <summary>
        /// The attribute of the trailing entry carrying the unread count as the badge shows it.
        /// It is written only when something is unread. It has to match the name the badge
        /// script reads.
        /// </summary>
        public const string UnreadAttribute = "data-unread";

        private readonly INotificationCenterManager _notificationCenterManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        /// <param name="notificationCenterManager">
        /// The manager used to read the newest notifications. Cannot be null.
        /// </param>
        public NotificationBellLinkFragment
        (
            IFragmentContext fragmentContext,
            INotificationCenterManager notificationCenterManager
        )
            : base(fragmentContext)
        {
            _notificationCenterManager = notificationCenterManager;
        }

        /// <summary>
        /// Renders the newest notifications followed by the entry that opens the center.
        /// </summary>
        /// <param name="renderContext">The context in which the fragment is rendered.</param>
        /// <param name="visualTree">The visual tree used for rendering the fragment.</param>
        /// <returns>
        /// The dropdown items, or the center entry alone when nothing has arrived yet.
        /// </returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request))
            {
                return null;
            }

            var notifications = _notificationCenterManager
                .GetNotifications(renderContext?.Request, limit: PreviewCount)
                .ToList();

            var nodes = new HtmlList();

            foreach (var notification in notifications)
            {
                nodes.Add(RenderItem(notification, renderContext, visualTree));
            }

            // no divider before the center entry: it stays pinned while the list scrolls and
            // draws its own separating line, which a divider scrolling away would not
            nodes.Add(RenderCenterItem(renderContext, visualTree));

            return nodes;
        }

        /// <summary>
        /// Renders the action that opens the details and labels unread entries with a badge.
        /// </summary>
        /// <param name="notification">The notification the entry shows.</param>
        /// <param name="renderContext">The render context used for translating and binding.</param>
        /// <param name="visualTree">The visual tree used for rendering the entry.</param>
        /// <returns>The rendered dropdown entry.</returns>
        private static IHtmlNode RenderItem
        (
            UserNotification notification,
            IRenderControlContext renderContext,
            IVisualTreeControl visualTree
        )
        {
            // the icon of the record the notification is about, falling back to the picture of
            // the person who caused it, and only then to the glyph for what happened
            var image = notification.SubjectIcon ?? ResolveActorImage(notification);

            var html = new ControlDropdownItemLink($"notification-{notification.Id:N}")
            {
                Image = _ => string.IsNullOrWhiteSpace(image) ? null : new UriEndpoint(image),
                Icon = _ => string.IsNullOrWhiteSpace(image) ? ResolveIcon(notification) : null,
                Text = _ => Describe(notification, renderContext),
                // a comment is read in the details, not in passing over the bell
                Tooltip = _ => I18N.Translate(renderContext, WebPortal.ObjectShareNotices.AnnouncementOf(notification)),
                PrimaryAction = _ => NotificationDetailModalFragment.Open(notification.Id, renderContext.Request)
            }
                .Render(renderContext, visualTree);

            if (!notification.Read && html is IHtmlElement element)
            {
                var label = I18N.Translate(renderContext, "kleenestar.core:notification.center.state.unread");
                element.AddUserAttribute("data-unread-label", label);
            }

            return html;
        }

        /// <summary>
        /// Renders the trailing entry that opens the notification center, carrying the number
        /// of unread notifications in its label and, for the badge on the bell, in its
        /// <see cref="UnreadAttribute"/> when there are any.
        /// </summary>
        /// <param name="renderContext">The render context used for translating and counting.</param>
        /// <param name="visualTree">The visual tree used for rendering the entry.</param>
        /// <returns>The rendered dropdown entry.</returns>
        private IHtmlNode RenderCenterItem(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var label = I18N.Translate(renderContext, "kleenestar.core:notification.center.showall");
            var unread = _notificationCenterManager.GetUnreadCount(renderContext?.Request);
            var badge = CountBadgeFormat.Format(unread, renderContext?.Request?.Culture);

            var html = new ControlDropdownItemLink(CenterItemId)
            {
                Icon = _ => new IconBell(),
                Text = _ => string.IsNullOrEmpty(badge) ? label : $"{label} ({badge})",
                Uri = _ => BindUri(CoreHub.GetUri<global::KleeneStar.Core.WWW.Notifications.Index>(), renderContext)
            }
                .Render(renderContext, visualTree);

            if (html is IHtmlElement element)
            {
                var endpoint = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Notifications.Bell>();
                element.AddUserAttribute("data-bell-uri", BindUri(endpoint, renderContext).ToString());
                element.AddUserAttribute("data-bell-domain", DataChangedNotifier.DomainName(typeof(UserNotification)));

                if (!string.IsNullOrEmpty(badge))
                {
                    element.AddUserAttribute(UnreadAttribute, badge);
                }
            }

            return html;
        }

        /// <summary>
        /// Returns the label of an entry: what happened, followed by what it happened to, and
        /// how long ago.
        /// </summary>
        /// <param name="notification">The notification being described.</param>
        /// <param name="renderContext">The render context used for translating.</param>
        /// <returns>The entry label.</returns>
        private static string Describe(UserNotification notification, IRenderControlContext renderContext)
        {
            var title = I18N.Translate(renderContext, notification.TitleKey);
            var subject = string.IsNullOrWhiteSpace(notification.Subject)
                ? title
                : $"{title} · {notification.Subject}";

            return $"{subject} · {DescribeActor(notification, renderContext)} · {DescribeAge(notification, renderContext)}";
        }

        /// <summary>
        /// Returns the name of the identity that caused the event, or the system when nothing
        /// but a job stands behind it.
        /// </summary>
        /// <param name="notification">The notification being described.</param>
        /// <param name="renderContext">The render context used for translating.</param>
        /// <returns>The name of the actor.</returns>
        private static string DescribeActor(UserNotification notification, IRenderControlContext renderContext)
        {
            var system = I18N.Translate(renderContext, "kleenestar.core:notification.center.actor.system");

            if (!notification.ActorId.HasValue)
            {
                return system;
            }

            return CoreHub.IdentityManager.GetIdentity(notification.ActorId.Value)?.Name ?? system;
        }

        /// <summary>
        /// Returns the picture of the identity that caused the event, used when the record the
        /// notification is about carries no icon of its own.
        /// </summary>
        /// <param name="notification">The notification being rendered.</param>
        /// <returns>The path of the picture, or <see langword="null"/>.</returns>
        private static string ResolveActorImage(UserNotification notification)
        {
            if (!notification.ActorId.HasValue)
            {
                return null;
            }

            return CoreHub.IdentityManager.GetIdentity(notification.ActorId.Value)?.Avatar?.Uri?.ToString();
        }

        /// <summary>
        /// Returns how long ago the notification arrived, in the coarsest unit that still says
        /// something.
        /// </summary>
        /// <param name="notification">The notification being described.</param>
        /// <param name="renderContext">The render context used for translating.</param>
        /// <returns>The age phrase.</returns>
        private static string DescribeAge(UserNotification notification, IRenderControlContext renderContext)
        {
            var elapsed = DateTime.UtcNow - notification.Created;

            if (elapsed < TimeSpan.FromMinutes(5))
            {
                return I18N.Translate(renderContext, "kleenestar.core:notification.center.age.now");
            }

            if (elapsed < TimeSpan.FromHours(1))
            {
                return Format(renderContext, "kleenestar.core:notification.center.age.minutes", (int)elapsed.TotalMinutes);
            }

            if (elapsed < TimeSpan.FromDays(1))
            {
                return Format(renderContext, "kleenestar.core:notification.center.age.hours", (int)elapsed.TotalHours);
            }

            return Format(renderContext, "kleenestar.core:notification.center.age.days", (int)elapsed.TotalDays);
        }

        /// <summary>
        /// Formats a translated pattern with a single count, never below one so an entry that
        /// just crossed a boundary does not read as "0 hours ago".
        /// </summary>
        /// <param name="renderContext">The render context used for translating.</param>
        /// <param name="key">The translation key of the pattern.</param>
        /// <param name="count">The count to insert.</param>
        /// <returns>The formatted phrase.</returns>
        private static string Format(IRenderControlContext renderContext, string key, int count)
        {
            return string.Format(CultureInfo.CurrentCulture, I18N.Translate(renderContext, key), Math.Max(1, count));
        }

        /// <summary>
        /// Returns the icon for a notification, derived from the heading key so a created,
        /// updated or deleted entry is recognizable before it is read.
        /// </summary>
        /// <param name="notification">The notification being rendered.</param>
        /// <returns>The icon of the entry.</returns>
        private static IIcon ResolveIcon(UserNotification notification)
        {
            var key = notification.TitleKey ?? string.Empty;

            if (key.EndsWith(".created", StringComparison.OrdinalIgnoreCase))
            {
                return new IconPlus();
            }

            if (key.EndsWith(".updated", StringComparison.OrdinalIgnoreCase))
            {
                return new IconPen();
            }

            if (key.EndsWith(".deleted", StringComparison.OrdinalIgnoreCase))
            {
                return new IconTrashCan();
            }

            if (key.EndsWith(".error", StringComparison.OrdinalIgnoreCase))
            {
                return new IconTriangleExclamation();
            }

            return new IconBell();
        }

        /// <summary>
        /// Binds a target URI to the route parameters of the current request.
        /// </summary>
        /// <param name="uri">The URI to bind.</param>
        /// <param name="renderContext">The render context carrying the request.</param>
        /// <returns>The bound URI.</returns>
        private static IUri BindUri(IUri uri, IRenderControlContext renderContext)
        {
            return renderContext?.Request is null ? uri : uri.BindParameters(renderContext.Request);
        }
    }
}
