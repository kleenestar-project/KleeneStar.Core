using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Profile
{
    /// <summary>
    /// Says, above the password form of the security page, why an account that has to change
    /// its password (<see cref="Model.Entities.Identity.PasswordChangeRequired"/>) was led here
    /// and cannot open another page yet (<see cref="PageGuardFragment"/>). Renders nothing for
    /// every other caller.
    /// </summary>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Security>]
    [Order(-1)]
    [Cache]
    public sealed class ProfilePasswordChangeRequiredFragment : FragmentControlPanel
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ProfilePasswordChangeRequiredFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the notice for an account that has to change its password.
        /// </summary>
        /// <remarks>
        /// Read per request: the fragment is cached and shared, so nothing about the caller may
        /// be stored on it.
        /// </remarks>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The notice, or <see langword="null"/>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var account = CoreHub.IdentityManager.GetCurrentIdentity(renderContext?.Request);

            if (account is null || !account.PasswordChangeRequired || !CoreHub.AuthenticationSourceManager.ManagesPassword(account))
            {
                return null;
            }

            return new ControlAlert("profile-password-change-required")
            {
                Head = _ => I18N.Translate(renderContext, "kleenestar.core:profile.security.password.required.label"),
                Text = _ => I18N.Translate(renderContext, "kleenestar.core:profile.security.password.required.description"),
                BackgroundColor = _ => new PropertyColorBackgroundAlert(TypeColorBackgroundAlert.Warning),
                Dismissibility = _ => TypeDismissibilityAlert.None
            }
                .Render(renderContext, visualTree);
        }
    }
}
