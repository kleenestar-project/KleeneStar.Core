using System;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WWW.Api._1_.Notifications
{
    /// <summary>
    /// Renders the current user's notification dropdown after a message queue update.
    /// </summary>
    public sealed class Bell : IRestApi
    {
        /// <summary>
        /// Renders the same header control and fragments as the notification center.
        /// </summary>
        /// <param name="request">The request that identifies the reader and the display language.</param>
        /// <returns>The current dropdown markup or a refusal for an anonymous request.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Get(IRequest request)
        {
            if (CoreHub.SessionManager.GetCurrentIdentityId(request) == Guid.Empty)
            {
                return new ResponseForbidden();
            }

            var page = CoreHub.ComponentHub.PageManager
                .GetPages(typeof(global::KleeneStar.Core.WWW.Notifications.Index), CoreHub.ApplicationContext)
                .First();
            var context = new RenderControlContext(null, page, request);
            var bell = new ControlWebAppHeaderNotification("wx-header-notifications");

            var response = new ResponseOK { Content = bell.Render(context, null)?.ToString() ?? string.Empty };
            response.Header.CacheControl = "no-store";

            return response.AddHeaderContentType("text/html; charset=utf-8");
        }
    }
}
