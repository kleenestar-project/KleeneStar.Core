using KleeneStar.Core.WebManager;
using System;
using System.Linq;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebCore.WebUri;

namespace KleeneStar.Core.WWW.Notifications
{
    /// <summary>
    /// Marks the notification named by the <c>id</c> query parameter as seen and continues to
    /// whatever it was about. The URL is <c>/notifications/read?id={guid}&amp;target={path}</c>.
    /// </summary>
    /// <remarks>
    /// The bell and the notification center open an entry in the detail dialog
    /// (<c>/api/1/notifications/detail</c>), which marks it read itself. This page remains for
    /// the explicit mark as read command and for links recorded before the dialog existed: it
    /// marks the entry, and the redirect then lands on the page the notification announced. A
    /// notification without a target returns to the center.
    /// </remarks>
    [Scope<IScopeGeneral>]
    public sealed class Read : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        private readonly INotificationCenterManager _notificationCenterManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="notificationCenterManager">
        /// The manager used to resolve and mark the addressed notification. Cannot be null.
        /// </param>
        public Read(INotificationCenterManager notificationCenterManager)
        {
            _notificationCenterManager = notificationCenterManager;
        }

        /// <summary>
        /// Processing of the resource: marks the addressed notification as seen, then
        /// redirects to what it was about.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            var request = renderContext?.Request;
            var id = request?.GetParameter<ParameterId>()?.Value;
            var target = request?.GetParameter("target")?.Value;

            if (Guid.TryParse(id, out var notificationId))
            {
                // the manager only touches rows owned by the calling identity, so a foreign id
                // marks nothing
                _notificationCenterManager.MarkRead(request, notificationId);
            }

            throw new RedirectException(ResolveTarget(target));
        }

        /// <summary>
        /// Returns where to go after the notification was marked as seen.
        /// </summary>
        /// <remarks>
        /// Only a path of this host is accepted. The target travels through the query string,
        /// so anything else would turn the link into an open redirect — a notification that
        /// forwards to a foreign site is exactly the shape a phishing link wants. Browsers read
        /// a backslash like a slash (<c>/\host</c> is <c>//host</c>) and drop control
        /// characters, so a target containing either is refused as well.
        /// </remarks>
        /// <param name="target">The target carried by the link, or <see langword="null"/>.</param>
        /// <returns>The URI to redirect to.</returns>
        private static IUri ResolveTarget(string target)
        {
            if (!string.IsNullOrWhiteSpace(target) &&
                target.StartsWith('/') &&
                !target.StartsWith("//", StringComparison.Ordinal) &&
                !target.Contains('\\') &&
                !target.Any(char.IsControl))
            {
                return new UriEndpoint(target);
            }

            return CoreHub.GetUri<Index>();
        }
    }
}
