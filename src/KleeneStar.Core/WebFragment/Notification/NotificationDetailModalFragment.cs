using System;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Notification
{
    /// <summary>
    /// Hosts the notification details opened from the bell or the notification center.
    /// </summary>
    [Section<SectionBodySecondary>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeAdmin>]
    [Condition<global::WebExpress.WebApp.WebCondition.ConditionLogin>]
    [Cache]
    public sealed class NotificationDetailModalFragment : ControlModalRemotePage, IFragmentControl<ControlModalRemotePage>
    {
        private const string ModalId = "modal-notification";

        /// <summary>
        /// Gets the context of the fragment.
        /// </summary>
        public IFragmentContext FragmentContext { get; }

        /// <summary>
        /// Initializes the notification dialog.
        /// </summary>
        /// <param name="fragmentContext">The context in which the fragment is used.</param>
        public NotificationDetailModalFragment(IFragmentContext fragmentContext)
            : base(ModalId)
        {
            FragmentContext = fragmentContext;
            Icon = _ => new IconBell();
            Header = _ => "kleenestar.core:notification.center.detail.title";
        }

        /// <summary>
        /// Creates the action that loads the selected notification into the shared dialog.
        /// </summary>
        /// <param name="notificationId">The id of the notification.</param>
        /// <param name="request">The request used to bind the detail route.</param>
        /// <returns>The action for a menu entry or table row.</returns>
        public static ActionModal Open(Guid notificationId, IRequest request)
        {
            var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Notifications.Detail>()
                .BindParameters(request)
                .Add(new UriQuery("id", notificationId.ToString()));

            return new ActionModal(ModalId, uri);
        }

        /// <summary>
        /// Renders the dialog for a signed in reader.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree of the current page.</param>
        /// <returns>The dialog or <see langword="null"/> if the login condition fails.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return FragmentContext.Conditions.Check(renderContext?.Request)
                ? base.Render(renderContext, visualTree)
                : null;
        }
    }
}
