using KleeneStar.Core.WebPermission;
using WebExpress.WebApp.WebScope;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebPage;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebScope;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Issue._objectkey_
{
    /// <summary>
    /// The dialog that sets whom an object is shared with, and sends it to them and to further
    /// addresses by e-mail.
    /// </summary>
    [WebIcon<IconShareNodes>]
    [Title("kleenestar.core:object.share.title")]
    [Scope<IScopeGeneral>]
    public sealed class Share : IPage<VisualTreeWebApp>, IScope
    {
        /// <summary>
        /// Renders the form with the current recipients chosen.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            var key = renderContext.Request.GetParameter<ObjectKeyParameter>()?.Value;
            var @object = CoreHub.ObjectManager.GetObjectByKey(key);

            if (!ContentAuthorization.MayShare(@object, renderContext.Request))
            {
                throw PageAuthorization.Refuse();
            }

            var organizations = CoreHub.OrganizationManager.GetOrganizations();
            var shares = CoreHub.ShareManager.GetShares(@object.Id).Select(x => x.IdentityId).ToHashSet();
            var audiences = CoreHub.ShareManager.GetAudienceShares().Where(x => x.ObjectId == @object.Id).ToList();
            var chosen = shares.Select(ShareTarget.Person)
                .Concat(audiences.Select(x => x.OrganizationId is Guid o ? ShareTarget.Organization(o) : ShareTarget.Group(x.GroupId ?? Guid.Empty)));

            var selection = new PresetInputSelection("object-share-targets", string.Join(";", chosen))
            {
                Name = _ => "targets",
                Label = _ => "kleenestar.core:object.share.label",
                MultiSelect = _ => true
            };

            void Offer(string heading, IEnumerable<(string Id, string Name)> entries, Func<WebExpress.WebCore.WebIcon.IIcon> icon)
            {
                var list = entries.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();

                if (list.Count == 0)
                {
                    return;
                }

                selection.Add(new SelectionHeader(heading));

                foreach (var entry in list)
                {
                    selection.Add(new ControlFormItemInputSelectionItem(entry.Id) { Text = _ => entry.Name, Icon = _ => icon() });
                }
            }

            Offer("kleenestar.core:object.share.organizations", organizations.Select(x => (ShareTarget.Organization(x.Id), x.Name)), () => new IconBuilding());
            Offer("kleenestar.core:object.share.groups", CoreHub.GroupManager.GetGroups(new Query<Group>())
                .Where(x => x.Id != Group.AuthenticatedId && x.Id != Group.AnonymousId)
                .Select(x => (ShareTarget.Group(x.Id), x.Name)), () => new IconUsers());
            // somebody already named stays offered, or saving would silently take them out
            Offer("kleenestar.core:object.share.people", CoreHub.IdentityManager.GetIdentities(new Query<Identity>())
                .Where(x => x.State == IdentityState.Active || shares.Contains(x.Id))
                .Select(x => (ShareTarget.Person(x.Id), x.Name)), () => new IconUser());

            var form = PortalDataForm.Create
            (
                "object-share-form",
                CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Shares.Index>()?.Add(new WebExpress.WebCore.WebUri.UriQuery("object", @object.Id.ToString()))?.ToString()
            );

            form.Add(new PortalFormTitle(null, "kleenestar.core:object.share.title"));
            form.Add(selection);
            form.Add(new ControlFormItemInputText("object-share-message")
            {
                Name = _ => "message",
                Label = _ => "kleenestar.core:object.share.message.label",
                Help = _ => "kleenestar.core:object.share.message.help",
                Format = _ => TypeEditTextFormat.Multiline,
                MaxLength = _ => ObjectShareNotices.MaxMessage
            });
            AddMail(form);
            form.AddPrimaryButton(new ControlFormItemButtonSubmit() { Text = _ => "kleenestar.core:servicerequest.save", Icon = _ => new IconCheck() });

            visualTree.Content.MainPanel.AddPrimary(form);
        }

        /// <summary>
        /// Adds the fields that share by e-mail, where the installation sends any.
        /// </summary>
        /// <param name="form">The form.</param>
        private static void AddMail(ControlDataForm form)
        {
            if (!ObjectShareNotices.CanMail)
            {
                return;
            }

            form.Add(new ControlFormItemInputCheck("object-share-mail")
            {
                Name = _ => "mail",
                Label = _ => "kleenestar.core:object.share.mail.label",
                Help = _ => "kleenestar.core:object.share.mail.help",
                Layout = _ => TypeLayoutCheck.Switch
            });
            form.Add(new ControlFormItemInputText("object-share-addresses")
            {
                Name = _ => "addresses",
                Label = _ => "kleenestar.core:object.share.addresses.label",
                Help = _ => "kleenestar.core:object.share.addresses.help",
                Placeholder = _ => "name@example.com"
            });
        }
    }
}
