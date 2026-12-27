using KleeneStar.Core;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Core.WebSettingPage;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebApp.WebSettingPage;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebSettingPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Settings.Portals
{
    /// <summary>
    /// The management of the portals: the views are fragments of this page.
    /// </summary>
    [Title("kleenestar.core:serviceportal.title")]
    [WebIcon<IconDoorOpen>]
    [SettingGroup<SettingGroupGeneralGeneral>()]
    [SettingSection(SettingSection.Primary)]
    [Policy<global::WebExpress.WebCore.WebPolicies.AuthenticatedAccessPolicy>]
    [Scope<IScopeAdmin>]
    public sealed class Index : ISettingPage<VisualTreeWebAppSetting>, IScopeAdmin
    {
        private readonly IServicePortalManager _manager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="manager">The portal manager.</param>
        public Index(IServicePortalManager manager)
        {
            _manager = manager;
        }

        /// <summary>
        /// Builds the page.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebAppSetting visualTree)
        {
            ServicePortalForms.Demand(renderContext, _manager);

            visualTree.Title = "kleenestar.core:serviceportal.title";
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:serviceportal.title";
            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => "kleenestar.core:serviceportal.intro",
                TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
            });
            visualTree.Content.MainPanel.Headline.AddPrimary(new ControlButtonLink("portal-portal-add")
            {
                Text = _ => "kleenestar.core:serviceportal.add",
                Icon = _ => new IconPlus(),
                BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary),
                PrimaryAction = _ => new ActionModal("modal-form", CoreHub.GetUri<Add.Index>(), TypeModalSize.Large)
            });
        }
    }
}
