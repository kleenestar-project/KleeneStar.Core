using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using System.Collections.Generic;
using System.Globalization;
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
    /// The card of the second factor on the profile's security page: whether the sign-in asks
    /// for a code, how many recovery codes are left, and the buttons that change it.
    /// </summary>
    /// <remarks>
    /// The buttons are answered by <c>kleenestar.core.profile.secondfactor.js</c>, which talks to
    /// <see cref="WWW.Api._1_.Profile.SecondFactor"/>. An account whose sign-in belongs to an
    /// external source has its second factor there; the password card above says so already.
    /// </remarks>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Profile.Security>]
    [Order(1)]
    [Cache]
    public sealed class ProfileSecondFactorFragment : FragmentControlPanel
    {
        /// <summary>
        /// The class the script adopts the card by.
        /// </summary>
        public const string CardClass = "wx-kleenestar-second-factor";

        /// <summary>
        /// The number of recovery codes left from which on the card warns.
        /// </summary>
        private const int FewRecoveryCodes = 3;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context in which this fragment is executed.</param>
        public ProfileSecondFactorFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Converts the control to an HTML representation.
        /// </summary>
        /// <param name="renderContext">The context in which the control is rendered.</param>
        /// <param name="visualTree">The visual tree representing the control's structure.</param>
        /// <returns>The card, or <see langword="null"/> for an account that can have none.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var account = CoreHub.IdentityManager.GetCurrentIdentity(renderContext?.Request);

            if (!CoreHub.SecondFactorManager.Applies(account))
            {
                return null;
            }

            var state = CoreHub.SecondFactorManager.GetState(account.Id);
            var required = CoreHub.SecondFactorManager.IsRequired();

            string Text(string key) => I18N.Translate(renderContext, "kleenestar.core:profile.security.secondfactor." + key);

            var nodes = new List<IHtmlNode>
            {
                new HtmlElementSectionH5(HtmlNodes.Text(Text("label"))),
                HtmlNodes.Paragraph("text-secondary", HtmlNodes.Text(state.Active && state.Activated is { } activated
                    ? I18N.Translate(renderContext.Request, "kleenestar.core:profile.security.secondfactor.active", ProfileRegionalFormats.Format(renderContext.Request, activated))
                    : Text("inactive")))
            };

            if (state.Active)
            {
                nodes.Add(HtmlNodes.Paragraph
                (
                    state.RecoveryCodesLeft <= FewRecoveryCodes ? "text-danger" : "text-secondary",
                    HtmlNodes.Text(I18N.Translate
                    (
                        renderContext.Request,
                        "kleenestar.core:profile.security.secondfactor.codesleft",
                        state.RecoveryCodesLeft.ToString(CultureInfo.InvariantCulture),
                        ISecondFactorManager.RecoveryCodeCount.ToString(CultureInfo.InvariantCulture)
                    ))
                ));
            }

            if (required)
            {
                nodes.Add(HtmlNodes.Paragraph("text-secondary", HtmlNodes.Text(Text("required"))));
            }

            var buttons = new List<IHtmlNode>
            {
                Button(state.Active ? "btn-secondary" : "btn-primary", "mobile-screen-button", "setup", Text(state.Active ? "move" : "setup"))
            };

            if (state.Active)
            {
                buttons.Add(Button("btn-secondary", "key", "codes", Text("codes")));

                if (!required)
                {
                    buttons.Add(Button("btn-outline-danger", "trash", "remove", Text("remove")));
                }
            }

            nodes.Add(HtmlNodes.Div("d-flex flex-wrap gap-2", buttons));
            nodes.Add(HtmlNodes.Paragraph("ks-second-factor-message text-danger mt-2 mb-0").With("role", "alert"));

            return HtmlNodes.Div(CardClass + " m-2 mt-4", nodes)
                .With("id", "profile-second-factor")
                .With("data-uri", CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Profile.SecondFactor>()?.ToString());
        }

        /// <summary>
        /// Builds a button the script answers.
        /// </summary>
        /// <param name="color">The class of its color.</param>
        /// <param name="icon">The name of its icon.</param>
        /// <param name="action">What it does.</param>
        /// <param name="text">Its label.</param>
        /// <returns>The button.</returns>
        private static HtmlElement Button(string color, string icon, string action, string text)
        {
            return HtmlNodes.Button("btn " + color, HtmlNodes.Icon(icon, "me-2"), HtmlNodes.Text(text))
                .With("data-action", action);
        }
    }
}
