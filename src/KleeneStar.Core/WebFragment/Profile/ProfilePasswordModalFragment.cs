using KleeneStar.Core.WebManager;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Profile
{
    /// <summary>
    /// The dialog of the security page in which the caller replaces their password, opened by
    /// the button of <see cref="ProfilePasswordFragment"/>.
    /// </summary>
    /// <remarks>
    /// The dialog is the framework's <see cref="ControlDataModalPasswordChange"/>: current
    /// password, new password and its repetition, checked in the browser and posted to
    /// <see cref="WWW.Api._1_.Profile.Password"/>, which refuses on the field it concerns;
    /// after the change the page reloads. An account that has to change its password
    /// (<see cref="Model.Entities.Identity.PasswordChangeRequired"/>) is led to the security page
    /// by <see cref="PageGuardFragment"/>, and the dialog opens there by itself with the reason.
    /// It is rendered for a signed-in internal account only; an external account's password is
    /// its source's.
    /// </remarks>
    [Section<SectionBodySecondary>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Security>]
    [Cache]
    public sealed class ProfilePasswordModalFragment : ControlDataModalPasswordChange, IFragmentControl<ControlDataModalPasswordChange>
    {
        /// <summary>
        /// The id of the dialog, which the button of <see cref="ProfilePasswordFragment"/> opens.
        /// </summary>
        public const string ModalId = "modal-password";

        /// <summary>
        /// Gets the context of the fragment.
        /// </summary>
        public IFragmentContext FragmentContext { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context in which the fragment is used.</param>
        public ProfilePasswordModalFragment(IFragmentContext fragmentContext)
            : base(ModalId)
        {
            FragmentContext = fragmentContext;
            Icon = _ => new IconKey();
            Header = _ => "kleenestar.core:profile.security.password.change.label";
            MinimumLength = _ => ICredentialManager.MinimumLength;
            Size = _ => TypeModalSize.Small;

            // read per request: the fragment is cached and shared, so nothing about the
            // caller may be stored on it
            Username = renderContext => CoreHub.IdentityManager.GetCurrentIdentity(renderContext?.Request)?.UserName;
            AutoShow = renderContext => CoreHub.IdentityManager.GetCurrentIdentity(renderContext?.Request)?.PasswordChangeRequired == true;
            Description = renderContext => CoreHub.IdentityManager.GetCurrentIdentity(renderContext?.Request)?.PasswordChangeRequired == true
                ? "kleenestar.core:profile.security.password.required.description"
                : "kleenestar.core:password.rules";

            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Profile.Password>();
        }

        /// <summary>
        /// Renders the dialog for a signed-in internal account and nothing for anybody else.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>The dialog, or <see langword="null"/>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var account = CoreHub.IdentityManager.GetCurrentIdentity(renderContext?.Request);

            if (account is null || !CoreHub.AuthenticationSourceManager.ManagesPassword(account))
            {
                return null;
            }

            return base.Render(renderContext, visualTree);
        }
    }
}
