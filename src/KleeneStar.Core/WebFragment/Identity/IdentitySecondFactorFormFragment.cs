using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Identity
{
    /// <summary>
    /// The form that removes the second factor of an account whose owner lost it.
    /// </summary>
    /// <remarks>
    /// The endpoint refuses the same callers and accounts; the notice here only spares an
    /// administrator a submission that could not succeed.
    /// </remarks>
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Settings.Identity._identityid_.SecondFactor>]
    [Cache]
    public sealed class IdentitySecondFactorFormFragment : FragmentControlDataFormAdd
    {
        /// <summary>
        /// Gets the hidden field that names the account.
        /// </summary>
        public ControlFormItemInputHidden IdentityId { get; } = new()
        {
            Name = _ => "IdentityId"
        };

        /// <summary>
        /// Gets the text that says what happens.
        /// </summary>
        public ControlFormItemStaticText Explanation { get; } = new()
        {
            Text = _ => "kleenestar.core:setting.identity.secondfactor.description"
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context in which this fragment is executed.</param>
        public IdentitySecondFactorFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Submit.Text = _ => "kleenestar.core:setting.identity.secondfactor.submit";
            Submit.Icon = _ => new IconShieldHalved();
            Submit.Color = _ => new PropertyColorButton(TypeColorButton.Danger);

            Add(IdentityId);
            Add(Explanation);

            this.DataService<global::KleeneStar.Core.WWW.Api._1_.Identities.SecondFactors>();
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>The form, or why the account's second factor is not reset here.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            var account = CoreHub.IdentityManager.GetIdentity(renderContext.Request.GetParameter<IdentityIdParameter>());

            var refusal = !AccountAuthorization.IsAdministrator(renderContext.Request)
                ? "kleenestar.core:setting.identity.secondfactor.forbidden"
                : account is null || !CoreHub.SecondFactorManager.IsActive(account.Id)
                    ? "kleenestar.core:setting.identity.secondfactor.none"
                    : account.Id == CoreHub.SessionManager.GetCurrentIdentityId(renderContext.Request)
                        ? "kleenestar.core:setting.identity.secondfactor.own"
                        : null;

            if (refusal is not null)
            {
                return new ControlAlert("identity-secondfactor-refused")
                {
                    Text = _ => I18N.Translate(renderContext, refusal),
                    BackgroundColor = _ => new PropertyColorBackgroundAlert(TypeColorBackgroundAlert.Info),
                    Dismissibility = _ => TypeDismissibilityAlert.None
                }
                    .Render(renderContext, visualTree);
            }

            renderContext.SetValue(IdentityId, new ControlFormInputValueString(account.Id.ToString()));

            return base.Render(renderContext, visualTree);
        }
    }
}
