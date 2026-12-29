using KleeneStar.Core.WebRestApi;
using System.Collections.Generic;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// Whom the object is shared with: people, groups and organizations. They reach it in the
    /// portal.
    /// </summary>
    [Section<SectionPropertyPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Issue._objectkey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Asset._objectkey_.Index>]
    [Scope<global::KleeneStar.Core.WebScope.IScopeObjectKindDetail>]
    [Order(6)]
    [Cache]
    public sealed class ObjectPropertySharingCardFragment : FragmentControlPanel
    {
        private readonly IObjectManager _objectManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        /// <param name="objectManager">The object manager.</param>
        public ObjectPropertySharingCardFragment(IFragmentContext fragmentContext, IObjectManager objectManager)
            : base(fragmentContext)
        {
            _objectManager = objectManager;
        }

        /// <summary>
        /// Renders the section.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The section, or null where it has nothing to say.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request))
            {
                return null;
            }

            var request = renderContext?.Request;
            var @object = _objectManager.GetObjectByKey(request?.GetParameter<ObjectKeyParameter>()?.Value);

            if (@object is null)
            {
                return null;
            }

            var shares = CoreHub.ShareManager.GetShares(@object.Id).ToList();
            var audiences = CoreHub.ShareManager.GetAudienceShares().Where(x => x.ObjectId == @object.Id).ToList();
            var portal = CoreHub.ClassManager.GetClass(@object.ClassId)?.PortalVisible == true;

            // sharing reaches people through the portal; where the portal shows nothing of
            // the class and nobody was named, there is nothing to offer
            if (!portal && shares.Count == 0 && audiences.Count == 0)
            {
                return null;
            }

            var section = new ControlSection("object-property-sharing-section")
            {
                Header = _ => "kleenestar.core:object.property.sharing.header",
                HeaderIcon = _ => new IconShareNodes(),
                Layout = _ => TypeLayoutSection.Rule
            };
            var list = new ControlPanel("object-property-sharing") { Classes = ["ks-people"] };
            var organizations = CoreHub.OrganizationManager.GetOrganizations().ToDictionary(x => x.Id, x => x.Name);

            foreach (var audience in audiences)
            {
                var name = audience.OrganizationId is Guid organizationId
                    ? organizations.GetValueOrDefault(organizationId)
                    : CoreHub.GroupManager.GetGroup(audience.GroupId ?? Guid.Empty)?.Name;

                if (name is not null)
                {
                    list.Add(new ObjectPersonRow($"object-property-sharing-{audience.Id:N}") { Name = name, Group = true });
                }
            }

            foreach (var share in shares)
            {
                if (CoreHub.IdentityManager.GetIdentity(share.IdentityId) is { } identity)
                {
                    list.Add(new ObjectPersonRow($"object-property-sharing-{identity.Id:N}")
                    {
                        Name = identity.Name,
                        Image = ObjectBoardProjection.AvatarImage(identity)
                    });
                }
            }

            if (shares.Count == 0 && audiences.Count == 0)
            {
                list.Add(new ControlText("object-property-sharing-empty")
                {
                    Text = _ => "kleenestar.core:object.property.sharing.empty",
                    Format = _ => TypeFormatText.Small,
                    TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
                });
            }

            section.Add(list);

            if (ContentAuthorization.MayShare(@object, request))
            {
                var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Issue._objectkey_.Share>()?.BindParameters(new ObjectKeyParameter(@object.Key));

                section.Add(new ControlButton("object-property-sharing-add")
                {
                    Text = _ => "kleenestar.core:object.property.sharing.add",
                    Icon = _ => new IconShareNodes(),
                    BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Secondary),
                    Outline = _ => true,
                    Size = _ => TypeSizeButton.Small,
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.Two, PropertySpacing.Space.None),
                    PrimaryAction = _ => new ActionModal("modal-form", uri)
                });
            }

            return section.Render(renderContext, visualTree);
        }
    }
}
