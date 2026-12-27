using WebExpress.WebCore.WebMessage;
using KleeneStar.Core;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebPortal;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebPage;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// What the pages of the portal management share.
    /// </summary>
    internal static class ServicePortalForms
    {
        /// <summary>
        /// Refuses a caller who does not manage portals.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="manager">The portal manager.</param>
        /// <returns>The caller.</returns>
        public static Guid Demand(IRenderContext renderContext, IServicePortalManager manager)
        {
            var caller = CoreHub.SessionManager.GetCurrentIdentityId(renderContext.Request);

            if (!manager.MayManage(caller))
            {
                throw PageAuthorization.Refuse();
            }

            return caller;
        }

        /// <summary>
        /// Returns the portal the route names, or null.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="manager">The portal manager.</param>
        /// <param name="caller">The caller.</param>
        /// <returns>The portal, or null.</returns>
        public static ServicePortal Find(IRenderContext renderContext, IServicePortalManager manager, Guid caller)
        {
            return Guid.TryParse(renderContext.Request.GetParameter<ServicePortalIdParameter>()?.Value, out var id)
                ? manager.GetServicePortals().FirstOrDefault(x => x.Id == id)
                : null;
        }

        /// <summary>
        /// Adds the form that creates or changes a portal to the page.
        /// </summary>
        /// <param name="visualTree">The visual tree.</param>
        /// <param name="item">The portal, or null for a new one.</param>
        public static void AddForm(VisualTreeWebApp visualTree, ServicePortal item)
        {
            var endpoint = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServicePortals.Index>();

            if (item is not null)
            {
                endpoint = endpoint?.Add(new UriQuery("id", item.Id.ToString()));
            }

            var form = PortalDataForm.Create("portal-portal-form", endpoint?.ToString(), TypeRestFormSuccess.FollowUri);
            var id = item?.Id.ToString() ?? string.Empty;

            form.Add(new PortalFormTitle(null, item is null ? "kleenestar.core:serviceportal.add" : "kleenestar.core:serviceportal.edit"));
            form.Add(new PresetHiddenInput("portal-portal-id") { Name = _ => "id", Value = _ => id });
            form.Add(new ControlFormItemInputText("portal-portal-name")
            {
                Name = _ => "name",
                Label = _ => "kleenestar.core:servicerequest.name",
                Required = _ => true,
                MaxLength = _ => 64
            });
            form.Add(PortalFields.Icon("portal-portal-icon"));
            form.Add(new ControlFormItemInputAvatar("portal-portal-background")
            {
                Name = _ => "background",
                Label = _ => "kleenestar.core:serviceportal.background",
                Shape = _ => TypeAvatarShape.Rect,
                OutputSize = _ => 1200,
                OutputFormat = _ => ContentType.Jpeg
            });
            form.Add(PortalFields.Editor("portal-portal-description", "description", "kleenestar.core:servicerequest.description"));

            var tenants = new PresetInputSelection("portal-portal-tenants", item is null ? string.Empty : string.Join(";", item.TenantIds))
            {
                Name = _ => "tenantIds",
                Label = _ => "kleenestar.core:serviceportal.tenants",
                Placeholder = _ => "kleenestar.core:serviceportal.audience.all",
                MultiSelect = _ => true
            };

            foreach (var tenant in CoreHub.TenantManager.GetTenants(new Query<Tenant>()).OrderBy(x => x.Name))
            {
                tenants.Add(new ControlFormItemInputSelectionItem(tenant.Id.ToString()) { Text = _ => tenant.Name, Icon = _ => new IconBuilding() });
            }

            form.Add(tenants);

            var groups = new PresetInputSelection("portal-portal-groups", item is null ? string.Empty : string.Join(";", item.GroupIds))
            {
                Name = _ => "groupIds",
                Label = _ => "kleenestar.core:serviceportal.groups",
                Placeholder = _ => "kleenestar.core:serviceportal.audience.all",
                MultiSelect = _ => true
            };

            foreach (var group in CoreHub.GroupManager.GetGroups(new Query<Group>()).OrderBy(x => x.Name))
            {
                groups.Add(new ControlFormItemInputSelectionItem(group.Id.ToString()) { Text = _ => group.Name, Icon = _ => new IconUsers() });
            }

            form.Add(groups);

            form.Add(PortalFields.State("portal-portal-active", item is null || item.Active));

            form.AddPrimaryButton(new ControlFormItemButtonSubmit() { Text = _ => "kleenestar.core:servicerequest.save", Icon = _ => new IconCheck() });
            visualTree.Content.MainPanel.AddPrimary(form);
        }
    }
}
