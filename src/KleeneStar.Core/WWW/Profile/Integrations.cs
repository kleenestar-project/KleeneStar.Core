using KleeneStar.Model.Entities;
using System.Linq;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Profile
{
    /// <summary>
    /// Displays the current sign-in source and the number of active personal tokens.
    /// </summary>
    [Title("kleenestar.core:profile.integrations.title")]
    [WebIcon<IconPlug>]
    [Scope<IScopeGeneral>]
    public sealed class Integrations : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Integrations()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.Headline.Title = I18N.Translate(renderContext, "kleenestar.core:profile.integrations.title");

            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate(renderContext, "kleenestar.core:profile.integrations.description"),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });

            var account = CoreHub.IdentityManager.GetCurrentIdentity(renderContext.Request);
            if (account is null)
            {
                return;
            }

            var source = CoreHub.AuthenticationSourceManager.Resolve(account);
            var active = CoreHub.AccessTokenManager.GetAccessTokens(account.Id).Count(x => x.State.IsActive());
            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate(renderContext, "kleenestar.core:profile.integrations.source",
                    source is null ? account.AuthenticationSource : I18N.Translate(renderContext, source.Name)),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });
            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate(renderContext, "kleenestar.core:profile.integrations.active", active),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });

            visualTree.Content.MainPanel.AddPrimary(new ControlButtonLink()
            {
                Text = _ => "kleenestar.core:profile.tokens.title",
                Icon = _ => new IconKey(),
                Uri = _ => CoreHub.GetUri<global::KleeneStar.Core.WWW.Profile.Tokens.Index>(),
                BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });
        }
    }
}
