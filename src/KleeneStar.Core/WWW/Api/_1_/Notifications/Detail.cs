using KleeneStar.Model.Entities;
using System;
using System.Globalization;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Api._1_.Notifications
{
    /// <summary>
    /// Serves the content of the notification detail dialog.
    /// </summary>
    /// <remarks>
    /// Reading is opening: a GET of <c>/api/1/notifications/detail?id={guid}</c> marks the
    /// owner's unread entry as read, because the dialog is the only reader of this address and
    /// what the reader saw there is what the read state records. Every other GET of the address
    /// (a retry, a prefetch) marks the entry as well; the change is idempotent and touches only
    /// the caller's own entry. An entry that is gone or belongs to somebody else is answered
    /// with the same notice and status 200, so the dialog shows it without a transport failure
    /// and the answer does not reveal whether the id exists.
    /// </remarks>
    public sealed class Detail : IRestApi
    {
        /// <summary>
        /// Opens the reader's notification and renders its message and optional object link.
        /// </summary>
        /// <param name="request">The request identifying the reader, notification and language.</param>
        /// <returns>
        /// The dialog content, a generic notice if the entry is unavailable, or a refusal for an
        /// anonymous request.
        /// </returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            if (CoreHub.SessionManager.GetCurrentIdentityId(request) == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var notification = Guid.TryParse(request?.GetParameter<ParameterId>()?.Value, out var id)
                ? CoreHub.NotificationCenterManager.Open(request, id)
                : null;
            var html = new HtmlList();
            html.Add(new HtmlElementMetadataTitle(I18N.Translate(request, "kleenestar.core:notification.center.detail.title")));
            html.Add(notification is null
                ? new HtmlElementTextContentP(I18N.Translate(request, "kleenestar.core:notification.center.detail.missing"))
                : Render(notification, request));

            var response = new ResponseOK();
            response.Content = html.ToString();
            response.Header.CacheControl = "no-store";

            return response.AddHeaderContentType("text/html; charset=utf-8");
        }

        /// <summary>
        /// Renders the subject, message and event metadata as plain text in the reader's language.
        /// </summary>
        /// <param name="notification">The notification opened by its owner.</param>
        /// <param name="request">The request used for translation and link resolution.</param>
        /// <returns>The content of the dialog body.</returns>
        private static IHtmlNode Render(UserNotification notification, IRequest request)
        {
            var body = new HtmlElementTextContentDiv { Class = "ks-notification-detail" };
            var summary = new HtmlElementTextContentDiv { Class = "ks-notification-summary" };
            var text = new HtmlElementTextContentDiv();
            if (!string.IsNullOrWhiteSpace(notification.Subject))
            {
                text.Add(new HtmlElementSectionH5(new HtmlText(notification.Subject)));
            }

            text.Add(new HtmlElementTextContentP(new HtmlText(I18N.Translate(request, notification.MessageKey))));
            summary.Add(text);

            var origin = CoreHub.HttpServerContext?.ExternalUri;
            var target = ObjectPath(notification.TargetUri, string.IsNullOrWhiteSpace(origin) ? request.Uri?.ToString() : origin);
            // a removal of a record with a page of its own is recorded without target
            // (CoreHub.AddRemovalNotification), so every stored target is still worth following
            if (target != null)
            {
                summary.Add(new HtmlElementTextSemanticsA
                (
                    new HtmlElementTextSemanticsI { Class = new IconArrowUpRightFromSquare().Class },
                    new HtmlText(I18N.Translate(request, "kleenestar.core:object.preview.open.label"))
                )
                {
                    Class = "btn btn-sm",
                    Href = target
                });
            }

            body.Add(summary);
            var created = notification.Created.ToLocalTime().ToString("g", request.Culture ?? CultureInfo.CurrentCulture);
            body.Add(new HtmlElementTextContentDl
            (
                new HtmlElementTextContentDt(new HtmlText(I18N.Translate(request, "kleenestar.core:notification.center.column.event"))),
                new HtmlElementTextContentDd(new HtmlText(I18N.Translate(request, notification.TitleKey))),
                new HtmlElementTextContentDt(new HtmlText(I18N.Translate(request, "kleenestar.core:notification.center.column.actor"))),
                new HtmlElementTextContentDd(new HtmlText(Table.DescribeActor(notification, request))),
                new HtmlElementTextContentDt(new HtmlText(I18N.Translate(request, "kleenestar.core:notification.center.column.created"))),
                new HtmlElementTextContentDd(new HtmlText(created))
            ));

            return body;
        }

        /// <summary>
        /// Converts a stored local route or an absolute application URL into a path on the current host.
        /// </summary>
        /// <param name="target">The address stored with the notification.</param>
        /// <param name="origin">The public application address or the current request address.</param>
        /// <returns>The local path including query and fragment, or null for an unusable address.</returns>
        private static string ObjectPath(string target, string origin)
        {
            if (string.IsNullOrWhiteSpace(target) || target.Contains('\\') || target.Any(char.IsControl))
            {
                return null;
            }

            if (!target.StartsWith('/'))
            {
                if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) ||
                    uri.Scheme is not ("http" or "https") ||
                    !Uri.TryCreate(origin, UriKind.Absolute, out var application) ||
                    uri.GetLeftPart(UriPartial.Authority) != application.GetLeftPart(UriPartial.Authority))
                {
                    return null;
                }

                target = uri.PathAndQuery + uri.Fragment;
            }

            return target.StartsWith("//", StringComparison.Ordinal) ? null : target;
        }
    }
}
