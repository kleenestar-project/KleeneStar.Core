using KleeneStar.Core.WebPermission;
using System;
using System.Collections.Generic;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment
{
    /// <summary>
    /// Refuses every page of the core application whose route the caller holds no permission on,
    /// before any of it reaches the browser. Renders nothing itself.
    /// </summary>
    /// <remarks>
    /// WebExpress offers no hook in front of a page, and the framework's own page policies
    /// cannot express a grant on a workspace or class (see <see cref="PageAuthorization"/>). A
    /// fragment standing in every page's primary section is rendered for every page, though, and
    /// a <c>ForbiddenException</c> thrown while the page is rendered ends the request the same way
    /// one thrown from <c>Process</c> does: nothing of the refused page is sent, and the server
    /// answers at the same address with the forbidden page or, for a caller who is not signed in,
    /// the sign-in prompt. <see cref="RouteAuthorization"/> says what each route
    /// demands; this fragment only asks it.
    /// <para>
    /// An account that has to change its password first
    /// (<see cref="Model.Entities.Identity.PasswordChangeRequired"/>) is sent to the security page
    /// of its profile from every other page, the same way: a <c>RedirectException</c> ends the
    /// request before anything of the page is sent. The security page and the reset page
    /// (<see cref="PasswordChangeExemptPages"/>) are where the password is changed, so they are
    /// let through.
    /// </para>
    /// </remarks>
    [Section<SectionContentPrimary>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeAdmin>]
    [Cache]
    public sealed class PageGuardFragment : FragmentControlPanel
    {
        /// <summary>
        /// The ids of the pages an account that has to change its password may still open: the
        /// pages that change it.
        /// </summary>
        public static readonly HashSet<string> PasswordChangeExemptPages = new(StringComparer.OrdinalIgnoreCase)
        {
            typeof(global::KleeneStar.Core.WWW.Profile.Security).FullName,
            typeof(global::KleeneStar.Core.WWW.SetPassword.Index).FullName
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public PageGuardFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Sends an account that has to change its password to the security page, and refuses
        /// the page when the caller holds no permission on its route.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns><see langword="null"/>.</returns>
        /// <exception cref="RedirectException">The caller has to change the password first.</exception>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var pageId = renderContext?.PageContext?.EndpointId?.ToString();

            if (MustChangePassword(pageId, renderContext?.Request))
            {
                throw new RedirectException(CoreHub.GetUri<global::KleeneStar.Core.WWW.Profile.Security>());
            }

            if (!RouteAuthorization.IsGranted(pageId, renderContext?.Request))
            {
                throw PageAuthorization.Refuse();
            }

            return null;
        }

        /// <summary>
        /// Returns whether the caller has to change the password before opening the page.
        /// </summary>
        /// <param name="pageId">The page's id - its full type name, lower-cased.</param>
        /// <param name="request">The request, or null for the ambient one (<see cref="WebManager.ISessionManager.GetCurrentIdentityId"/>).</param>
        /// <returns>
        /// <see langword="true"/> when the signed-in account carries
        /// <see cref="Model.Entities.Identity.PasswordChangeRequired"/>, its password is this
        /// installation's to change, and the page is none of <see cref="PasswordChangeExemptPages"/>.
        /// </returns>
        public static bool MustChangePassword(string pageId, IRequest request)
        {
            if (pageId is not null && PasswordChangeExemptPages.Contains(pageId))
            {
                return false;
            }

            var account = CoreHub.IdentityManager.GetCurrentIdentity(request);

            // an external account's password is its source's: nothing here could change it
            return account is not null
                && account.PasswordChangeRequired
                && CoreHub.AuthenticationSourceManager.ManagesPassword(account);
        }
    }
}
