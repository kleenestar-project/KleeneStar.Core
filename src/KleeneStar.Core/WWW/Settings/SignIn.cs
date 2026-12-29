using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebSettingPage;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSettingPage;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebSettingPage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Settings
{
    /// <summary>
    /// The setting page of what a sign-in has to bring: whether every internal account needs a
    /// second factor.
    /// </summary>
    [Title("kleenestar.core:setting.signin.title")]
    [WebIcon<IconShieldHalved>]
    [SettingGroup<SettingGroupIdentityGeneral>()]
    [SettingSection(SettingSection.Primary)]
    [Policy<global::WebExpress.WebCore.WebPolicies.AuthenticatedAccessPolicy>]
    [Scope<IScopeAdmin>]
    public sealed class SignIn : ISettingPage<VisualTreeWebAppSetting>, IScopeAdmin
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public SignIn()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebAppSetting visualTree)
        {
            if (!AccountAuthorization.IsAdministrator(renderContext.Request))
            {
                throw PageAuthorization.Refuse();
            }

            var manager = CoreHub.SecondFactorManager;
            var protectedIds = manager.GetProtectedIdentityIds();
            var accounts = CoreHub.IdentityManager.GetIdentities(new Query<Model.Entities.Identity>()).Where(manager.Applies).ToList();

            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate(renderContext, "kleenestar.core:setting.signin.description"),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });

            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => I18N.Translate
                (
                    renderContext.Request,
                    "kleenestar.core:setting.signin.count",
                    accounts.Count(x => protectedIds.Contains(x.Id)).ToString(CultureInfo.InvariantCulture),
                    accounts.Count.ToString(CultureInfo.InvariantCulture)
                ),
                TextColor = _ => new PropertyColorText(TypeColorText.Secondary),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two)
            });
        }
    }
}
