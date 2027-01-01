using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Profile
{
    /// <summary>
    /// Sidebar link to the "tenant and role" page (active tenant, role, department, deputy).
    /// </summary>
    [Section<SectionSidebarPreferences>]
    [Order(2)]
    [Scope<global::KleeneStar.Core.WWW.Profile.Index>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Account>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Tenant>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Appearance>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Notifications>]
    [Scope<global::KleeneStar.Core.WWW.Profile.StartPage>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Security>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Sessions.Index>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Tokens.Index>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Integrations>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Data>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Delete>]
    [Cache]
    public sealed class ProfileSidebarTenantLinkFragment : FragmentControlSidebarItemLink
    {
        private static readonly IUri _uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Profile.Tenant>();

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">
        /// The context associated with the fragment, providing necessary data and services for
        /// its operation. Cannot be null.
        /// </param>
        public ProfileSidebarTenantLinkFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Icon = _ => new IconBuilding();
            Text = _ => "kleenestar.core:profile.tenant.title";
            Uri = _ => _uri;
            Active = renderContext => ProfileSidebarUriHelper.IsActive(renderContext, _uri)
                ? TypeActive.Active
                : TypeActive.None;
        }

        /// <summary>
        /// Convert the fragment to HTML.
        /// </summary>
        /// <param name="renderContext">
        /// The context in which the fragment is rendered.
        /// </param>
        /// <param name="visualTree">
        /// The visual tree used for rendering the fragment.
        /// </param>
        /// <returns>
        /// An HTML node representing the rendered fragments. Can be null if no nodes are present.
        /// </returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree);
        }
    }
}
