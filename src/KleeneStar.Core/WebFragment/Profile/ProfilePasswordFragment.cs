using System.Globalization;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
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
    /// The password card of the security page: when the caller's password was last set and the
    /// button that opens the password dialog (<see cref="ProfilePasswordModalFragment"/>), or -
    /// for an account whose credentials an external source owns - where to change it instead.
    /// </summary>
    /// <remarks>
    /// The two are one fragment because the question is one: whose is this password? An
    /// internal account's is this installation's, and the owner changes it in the dialog by
    /// proving the current one. An external account's is its source's, and a dialog here could
    /// only ever be refused.
    /// </remarks>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Security>]
    [Cache]
    public sealed class ProfilePasswordFragment : FragmentControlPanel
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ProfilePasswordFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the card for an internal account, the pointer to the source for an external
        /// one, and nothing for a caller who is not signed in.
        /// </summary>
        /// <remarks>
        /// Read per request: the fragment is cached and shared, so nothing about the caller may
        /// be stored on it.
        /// </remarks>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>An HTML node representing the rendered control.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var account = CoreHub.IdentityManager.GetCurrentIdentity(renderContext?.Request);

            if (account is null)
            {
                return null;
            }

            if (!CoreHub.AuthenticationSourceManager.ManagesPassword(account))
            {
                var source = CoreHub.AuthenticationSourceManager.Resolve(account);
                var name = source is null ? account.AuthenticationSource : I18N.Translate(renderContext, source.Name);

                return new ControlAlert("profile-password-external")
                {
                    Head = _ => I18N.Translate(renderContext, "kleenestar.core:profile.security.password.label"),
                    Text = _ => I18N.Translate(renderContext.Request, "kleenestar.core:profile.security.password.external", name),
                    BackgroundColor = _ => new PropertyColorBackgroundAlert(TypeColorBackgroundAlert.Info),
                    Dismissibility = _ => TypeDismissibilityAlert.None
                }
                    .Render(renderContext, visualTree);
            }

            var changed = account.PasswordChanged.HasValue
                ? I18N.Translate
                (
                    renderContext.Request,
                    "kleenestar.core:profile.security.password.lastchanged",
                    account.PasswordChanged.Value.ToLocalTime().ToString("g", renderContext.Request?.Culture ?? CultureInfo.CurrentCulture)
                )
                : I18N.Translate(renderContext, "kleenestar.core:profile.security.password.help");

            return new ControlPanel("profile-password")
            {
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            }
                .Add
                (
                    new ControlText()
                    {
                        Text = _ => I18N.Translate(renderContext, "kleenestar.core:profile.security.password.label"),
                        Format = _ => TypeFormatText.H5
                    },
                    new ControlText()
                    {
                        Text = _ => changed,
                        TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
                    },
                    new ControlButton()
                    {
                        Text = _ => I18N.Translate(renderContext, "kleenestar.core:profile.security.password.change.label"),
                        Icon = _ => new IconKey(),
                        BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary),
                        PrimaryAction = _ => new ActionModal(ProfilePasswordModalFragment.ModalId)
                    }
                )
                .Render(renderContext, visualTree);
        }
    }
}
