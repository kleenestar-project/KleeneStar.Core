using KleeneStar.Core;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebIdentity;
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

namespace KleeneStar.Core.WWW.Settings.Organizations
{
    /// <summary>
    /// The management of the organizations: the views are fragments of this page.
    /// </summary>
    [Title("kleenestar.core:organization.title")]
    [WebIcon<IconBuilding>]
    [SettingGroup<SettingGroupIdentityGeneral>()]
    [SettingSection(SettingSection.Primary)]
    [Policy<global::WebExpress.WebCore.WebPolicies.AuthenticatedAccessPolicy>]
    [Scope<IScopeAdmin>]
    public sealed class Index : ISettingPage<VisualTreeWebAppSetting>, IScopeAdmin
    {
        private readonly IOrganizationManager _manager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="manager">The organization manager.</param>
        public Index(IOrganizationManager manager)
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
            OrganizationForms.Demand(renderContext);

            visualTree.Title = "kleenestar.core:organization.title";
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:organization.title";
            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => "kleenestar.core:organization.intro",
                TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
            });

            // approvals of these go to the reviewers of their steps, so it is worth knowing
            var (without, all) = Responsibility.Load().Count(OrganizationResponsibility.Head);

            visualTree.Content.MainPanel.AddPrimary(new ControlText("organization-without-head")
            {
                Text = _ => string.Format(I18N.Translate(renderContext, "kleenestar.core:organization.head.without"), without, all),
                TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
            });
            visualTree.Content.MainPanel.Headline.AddPrimary(new ControlButtonLink("organization-add")
            {
                Text = _ => "kleenestar.core:organization.add",
                Icon = _ => new IconPlus(),
                BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary),
                PrimaryAction = _ => new ActionModal("modal-form", CoreHub.GetUri<Add.Index>(), TypeModalSize.Large)
            });
        }
    }
}
