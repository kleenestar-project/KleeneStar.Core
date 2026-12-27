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

namespace KleeneStar.Core.WWW.Settings.Portals._portalid_.Delete
{
    /// <summary>
    /// Confirms the removal of a portal.
    /// </summary>
    [WebIcon<IconClipboardList>]
    [Policy<global::WebExpress.WebCore.WebPolicies.AuthenticatedAccessPolicy>]
    [Scope<IScopeAdmin>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeAdmin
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
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            var caller = ServicePortalForms.Demand(renderContext, _manager);
            visualTree.Title = "kleenestar.core:serviceportal.delete";

            var item = ServicePortalForms.Find(renderContext, _manager, caller);

            if (item is null)
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlText() { Text = _ => "kleenestar.core:serviceportal.not-found" });
                return;
            }

            var form = PortalDataForm.Create
            (
                "portal-portal-delete-form",
                CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServicePortals.Delete>()?.ToString(),
                WebExpress.WebApp.WebControl.TypeRestFormSuccess.FollowUri
            );

            form.Add(new PortalFormTitle(null, "kleenestar.core:serviceportal.delete"));
            form.Add(new ControlFormItemStaticText() { Text = _ => item.Name, Classes = ["fw-bold"] });
            form.Add(new ControlFormItemStaticText() { Text = _ => "kleenestar.core:serviceportal.delete.description" });
            form.Add(new KleeneStar.Core.WebControl.PresetHiddenInput("portal-portal-delete-id") { Name = _ => "id", Value = _ => item.Id.ToString() });
            form.AddPrimaryButton(new ControlFormItemButtonSubmit()
            {
                Text = _ => "kleenestar.core:serviceportal.delete",
                Icon = _ => new IconTrash()
            });
            visualTree.Content.MainPanel.AddPrimary(form);
        }
    }
}
