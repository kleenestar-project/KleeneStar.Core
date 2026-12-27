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

namespace KleeneStar.Core.WWW.Settings.Organizations._organizationid_
{
    /// <summary>
    /// Changes a portal.
    /// </summary>
    [WebIcon<IconClipboardList>]
    [SegmentGuid<OrganizationIdParameter>]
    [Policy<global::WebExpress.WebCore.WebPolicies.AuthenticatedAccessPolicy>]
    [Scope<IScopeAdmin>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeAdmin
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
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            OrganizationForms.Demand(renderContext);
            var item = OrganizationForms.Find(renderContext, _manager);

            if (item is null)
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlText() { Text = _ => "kleenestar.core:organization.not-found" });
                return;
            }

            visualTree.Title = "kleenestar.core:organization.edit";
            OrganizationForms.AddForm(visualTree, item);
        }
    }
}
