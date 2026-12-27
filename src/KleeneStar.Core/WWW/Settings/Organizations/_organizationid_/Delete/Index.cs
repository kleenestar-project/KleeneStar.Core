using KleeneStar.Core;
using KleeneStar.Core.WebAttribute;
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

namespace KleeneStar.Core.WWW.Settings.Organizations._organizationid_.Delete
{
    /// <summary>
    /// Confirms the removal of a portal.
    /// </summary>
    [WebIcon<IconClipboardList>]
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
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            OrganizationForms.Demand(renderContext);
            visualTree.Title = "kleenestar.core:organization.delete";

            var item = OrganizationForms.Find(renderContext, _manager);

            if (item is null)
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlText() { Text = _ => "kleenestar.core:organization.not-found" });
                return;
            }

            var form = PortalDataForm.Create
            (
                "organization-delete-form",
                CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Organizations.Delete>()?.ToString(),
                WebExpress.WebApp.WebControl.TypeRestFormSuccess.FollowUri
            );

            form.Add(new PortalFormTitle(null, "kleenestar.core:organization.delete"));
            form.Add(new ControlFormItemStaticText() { Text = _ => item.Name, Classes = ["fw-bold"] });
            form.Add(new ControlFormItemStaticText() { Text = _ => "kleenestar.core:organization.delete.description" });
            form.Add(new KleeneStar.Core.WebControl.PresetHiddenInput("organization-delete-id") { Name = _ => "id", Value = _ => item.Id.ToString() });
            form.AddPrimaryButton(new ControlFormItemButtonSubmit()
            {
                Text = _ => "kleenestar.core:organization.delete",
                Icon = _ => new IconTrash()
            });
            visualTree.Content.MainPanel.AddPrimary(form);
        }
    }
}
