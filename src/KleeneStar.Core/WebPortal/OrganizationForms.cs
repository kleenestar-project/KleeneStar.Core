using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebPage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// The forms of the organization settings.
    /// </summary>
    internal static class OrganizationForms
    {
        /// <summary>
        /// Refuses everybody but administrators.
        /// </summary>
        /// <param name="renderContext">The page being rendered.</param>
        public static void Demand(IRenderContext renderContext)
        {
            if (!AccountAuthorization.IsAdministrator(renderContext.Request))
            {
                throw PageAuthorization.Refuse();
            }
        }

        /// <summary>
        /// Reads the organization the address names.
        /// </summary>
        /// <param name="renderContext">The page being rendered.</param>
        /// <param name="manager">The organization manager.</param>
        /// <returns>The organization, or null.</returns>
        public static Organization Find(IRenderContext renderContext, IOrganizationManager manager)
        {
            return Guid.TryParse(renderContext.Request.GetParameter<OrganizationIdParameter>()?.Value, out var id)
                ? manager.GetOrganizations().FirstOrDefault(x => x.Id == id)
                : null;
        }

        /// <summary>
        /// Adds the form that creates or changes an organization.
        /// </summary>
        /// <param name="visualTree">The page.</param>
        /// <param name="item">The organization, or null to create one.</param>
        public static void AddForm(VisualTreeWebApp visualTree, Organization item)
        {
            var endpoint = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Organizations.Index>();
            if (item is not null)
            {
                endpoint = endpoint?.Add(new UriQuery("id", item.Id.ToString()));
            }

            var form = PortalDataForm.Create("organization-form", endpoint?.ToString(), TypeRestFormSuccess.FollowUri);
            var id = item?.Id.ToString() ?? string.Empty;

            form.Add(new PortalFormTitle(item is null ? "kleenestar.core:organization.add" : "kleenestar.core:organization.edit"));
            form.Add(new PresetHiddenInput("organization-id") { Name = _ => "id", Value = _ => id });
            form.Add(new ControlFormItemInputText("organization-name")
            {
                Name = _ => "name",
                Label = _ => "kleenestar.core:servicerequest.name",
                Required = _ => true,
                MaxLength = _ => 64
            });
            form.Add(PortalFields.Editor("organization-description", "description", "kleenestar.core:servicerequest.description"));

            // itself and what stands beneath it cannot be the parent
            var excluded = item is null
                ? []
                : CoreHub.OrganizationManager.GetDescendantsOf(item.Id).Select(x => x.Id).Append(item.Id).ToHashSet();
            var parent = new PresetInputSelection("organization-parent", item?.ParentId?.ToString() ?? string.Empty)
            {
                Name = _ => "parentId",
                Label = _ => "kleenestar.core:organization.parent"
            };

            foreach (var entry in CoreHub.OrganizationManager.GetOrganizations()
                .Where(x => !excluded.Contains(x.Id))
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                parent.Add(new ControlFormItemInputSelectionItem(entry.Id.ToString()) { Text = _ => entry.Name, Icon = _ => new IconBuilding() });
            }

            form.Add(parent);
            form.Add(Members("organization-tenants", "tenantIds", "kleenestar.core:organization.tenants", item?.TenantIds,
                CoreHub.TenantManager.GetTenants(new Query<Tenant>()).Select(x => (x.Id, x.Name)), () => new IconBuilding()));
            form.Add(Members("organization-groups", "groupIds", "kleenestar.core:organization.groups", item?.GroupIds,
                CoreHub.GroupManager.GetGroups(new Query<Group>())
                    .Where(x => x.Id != Group.AuthenticatedId && x.Id != Group.AnonymousId)
                    .Select(x => (x.Id, x.Name)), () => new IconUsers()));
            form.Add(Members("organization-identities", "identityIds", "kleenestar.core:organization.identities", item?.IdentityIds,
                CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).Select(x => (x.Id, x.Name)), () => new IconUser()));

            // who approves for the members, and what the fields of objects call the organization
            form.Add(Members("organization-head", "headIds", "kleenestar.core:organization.head",
                [.. (item?.Responsibilities ?? []).Where(x => OrganizationBlocks.IsHead(x.Function)).SelectMany(x => x.GroupIds.Concat(x.IdentityIds))],
                CoreHub.GroupManager.GetGroups(new Query<Group>())
                    .Where(x => x.Id != Group.AuthenticatedId && x.Id != Group.AnonymousId)
                    .Select(x => (x.Id, x.Name, (WebExpress.WebCore.WebIcon.IIcon)new IconUsers()))
                    .Concat(CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).Select(x => (x.Id, x.Name, (WebExpress.WebCore.WebIcon.IIcon)new IconUser()))),
                "kleenestar.core:organization.head.help"));
            form.Add(OrganizationBlocks.Create(item));
            form.Add(new ControlFormItemInputText("organization-codes")
            {
                Name = _ => "codes",
                Label = _ => "kleenestar.core:organization.codes",
                Help = _ => "kleenestar.core:organization.codes.help",
                Format = _ => TypeEditTextFormat.Multiline
            });
            form.AddPrimaryButton(new ControlFormItemButtonSubmit() { Text = _ => "kleenestar.core:servicerequest.save", Icon = _ => new IconCheck() });

            visualTree.Content.MainPanel.AddPrimary(form);
        }

        /// <summary>
        /// Builds the searchable selection of one kind of member.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="name">The name in the payload.</param>
        /// <param name="label">The i18n key of the label.</param>
        /// <param name="chosen">The chosen identifiers, or null.</param>
        /// <param name="offered">What can be chosen.</param>
        /// <param name="icon">The icon of an entry.</param>
        /// <returns>The selection.</returns>
        private static PresetInputSelection Members(string id, string name, string label, List<Guid> chosen, IEnumerable<(Guid Id, string Name)> offered, Func<WebExpress.WebCore.WebIcon.IIcon> icon)
        {
            return Members(id, name, label, chosen, offered.Select(x => (x.Id, x.Name, icon())), null);
        }

        /// <summary>
        /// Builds the searchable selection of members of several kinds.
        /// </summary>
        /// <param name="id">The id of the control.</param>
        /// <param name="name">The name in the payload.</param>
        /// <param name="label">The i18n key of the label.</param>
        /// <param name="chosen">The chosen identifiers, or null.</param>
        /// <param name="offered">What can be chosen, each with its icon.</param>
        /// <param name="help">The i18n key of the help, or null.</param>
        /// <returns>The selection.</returns>
        private static PresetInputSelection Members(string id, string name, string label, List<Guid> chosen, IEnumerable<(Guid Id, string Name, WebExpress.WebCore.WebIcon.IIcon Icon)> offered, string help)
        {
            var selection = new PresetInputSelection(id, string.Join(";", chosen ?? []))
            {
                Name = _ => name,
                Label = _ => label,
                Help = _ => help,
                MultiSelect = _ => true
            };

            foreach (var entry in offered.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                selection.Add(new ControlFormItemInputSelectionItem(entry.Id.ToString()) { Text = _ => entry.Name, Icon = _ => entry.Icon });
            }

            return selection;
        }
    }
}
