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

namespace KleeneStar.Core.WWW.Settings.Portals._portalid_.Preview
{
    /// <summary>
    /// Shows a portal: the detail beside the list.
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
        /// Builds the page.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            var caller = ServicePortalForms.Demand(renderContext, _manager);
            var item = ServicePortalForms.Find(renderContext, _manager, caller);

            if (item is null)
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlText() { Text = _ => "kleenestar.core:serviceportal.not-found" });
                return;
            }

            var panel = visualTree.Content.MainPanel;
            var name = item.Name;
            var edit = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.Portals._portalid_.Index>()?.BindParameters(new ServicePortalIdParameter(item.Id));
            var delete = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.Portals._portalid_.Delete.Index>()?.BindParameters(new ServicePortalIdParameter(item.Id));

            visualTree.Title = name;
            panel.Headline.Title = name;
            panel.Headline.AddPrimary
            (
                new ControlButtonLink("portal-portal-preview-edit")
                {
                    Text = _ => "kleenestar.core:serviceportal.edit",
                    Icon = _ => new IconPenToSquare(),
                    BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary),
                    PrimaryAction = _ => new ActionModal("modal-form", edit, TypeModalSize.Large)
                },
                new ControlButtonLink("portal-portal-preview-delete")
                {
                    Text = _ => "kleenestar.core:servicerequest.delete",
                    Icon = _ => new IconTrash(),
                    BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Danger),
                    PrimaryAction = _ => new ActionModal("modal-form", delete)
                }
            );
            panel.AddPrimary(new ControlContent()
            {
                Content = _ => ProseText.ToDocument(item.Description),
                Format = _ => TypeFormatContent.RichText
            });

            var knowledge = _manager.GetKnowledgeClasses(item);

            if (knowledge.Count > 0)
            {
                var names = string.Join(", ", knowledge.Select(ServicePortalForms.KnowledgeClassName));

                panel.AddPrimary
                (
                    new ControlText()
                    {
                        Text = _ => "kleenestar.core:serviceportal.knowledge",
                        TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
                    },
                    new ControlText() { Text = _ => names }
                );
            }
        }
    }
}
