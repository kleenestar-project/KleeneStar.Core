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

namespace KleeneStar.Core.WWW.Settings.ServiceRequests
{
    /// <summary>
    /// The service requests the caller maintains: add, change and remove.
    /// </summary>
    [WebIcon<IconClipboardList>]
    [SettingGroup<SettingGroupGeneralGeneral>()]
    [SettingSection(SettingSection.Primary)]
    [Title("kleenestar.core:servicerequest.title")]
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
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebAppSetting visualTree)
        {
            // the table and the list beside it are the view fragments of this page
            ServiceRequestForms.Demand(renderContext, _manager);

            visualTree.Title = "kleenestar.core:servicerequest.title";
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:servicerequest.title";

            visualTree.Content.MainPanel.AddPrimary(new ControlText()
            {
                Text = _ => "kleenestar.core:servicerequest.intro",
                TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
            });
            visualTree.Content.MainPanel.Headline.AddPrimary(new ControlButtonLink("portal-servicerequest-add")
            {
                Text = _ => "kleenestar.core:servicerequest.add",
                Icon = _ => new IconPlus(),
                BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary),
                PrimaryAction = _ => new ActionModal("modal-form", CoreHub.GetUri<Add.Index>(), TypeModalSize.Large)
            });
        }
    }
}
