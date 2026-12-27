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
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebSettingPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Preview
{
    /// <summary>
    /// Shows a service request: the detail beside the list.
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
            var caller = ServiceRequestForms.Demand(renderContext, _manager);
            var item = _manager.GetServiceRequest(caller, ServiceRequestForms.Id(renderContext));
            var panel = visualTree.Content.MainPanel;

            if (item is null)
            {
                panel.AddPrimary(new ControlText() { Text = _ => "kleenestar.core:servicerequest.not-found" });
                return;
            }

            var name = item.Name;
            var parameter = new TemplateIdParameter(item.Id);
            var edit = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Index>()?.BindParameters(parameter);
            var copy = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Copy.Index>()?.BindParameters(parameter);
            var delete = CoreHub.GetUri<global::KleeneStar.Core.WWW.Settings.ServiceRequests._templateid_.Delete.Index>()?.BindParameters(parameter);

            visualTree.Title = name;
            panel.Headline.Title = name;
            panel.Headline.AddPrimary
            (
                Button("portal-servicerequest-preview-edit", "kleenestar.core:servicerequest.edit", new IconPenToSquare(), TypeColorButton.Primary, edit, TypeModalSize.Large),
                Button("portal-servicerequest-preview-copy", "kleenestar.core:servicerequest.copy", new IconCopy(), TypeColorButton.Secondary, copy, TypeModalSize.Large),
                Button("portal-servicerequest-preview-delete", "kleenestar.core:servicerequest.delete", new IconTrash(), TypeColorButton.Danger, delete, TypeModalSize.Default)
            );

            Field(renderContext, visualTree, "requesttype", item.RequestTypeName);
            Field(renderContext, visualTree, "state", I18N.Translate(renderContext, item.Active ? "kleenestar.core:servicerequest.state.active" : "kleenestar.core:servicerequest.state.archived"));
            Field(renderContext, visualTree, "priority", item.Priority);
            Field(renderContext, visualTree, "portal", item.PortalIds.Count > 0
                ? string.Join(", ", item.PortalIds.Select(x => KleeneStar.Core.CoreHub.ServicePortalManager.GetServicePortal(x)?.Name).Where(x => x is not null))
                : I18N.Translate(renderContext, "kleenestar.core:servicerequest.portal.all"));
            Document(renderContext, visualTree, "description", item.Description);
            Field(renderContext, visualTree, "summary", item.Summary);
            Document(renderContext, visualTree, "details", item.Details);
        }

        private static ControlButtonLink Button(string id, string text, IIcon icon, TypeColorButton color, IUri uri, TypeModalSize size)
        {
            return new ControlButtonLink(id)
            {
                Text = _ => text,
                Icon = _ => icon,
                BackgroundColor = _ => new PropertyColorButton(color),
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two, PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.None),
                PrimaryAction = _ => new ActionModal("modal-form", uri, size)
            };
        }

        private static void Document(IRenderContext renderContext, VisualTreeWebApp visualTree, string key, string value)
        {
            if (ProseText.IsEmpty(value))
            {
                return;
            }

            var label = I18N.Translate(renderContext, "kleenestar.core:servicerequest." + key);

            visualTree.Content.MainPanel.AddPrimary
            (
                new ControlText()
                {
                    Text = _ => label,
                    TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
                },
                new ControlContent()
                {
                    Content = _ => ProseText.ToDocument(value),
                    Format = _ => TypeFormatContent.RichText
                }
            );
        }

        private static void Field(IRenderContext renderContext, VisualTreeWebApp visualTree, string key, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            var label = I18N.Translate(renderContext, "kleenestar.core:servicerequest." + key);

            visualTree.Content.MainPanel.AddPrimary
            (
                new ControlText()
                {
                    Text = _ => label,
                    TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
                },
                new ControlText()
                {
                    Text = _ => value,
                    Styles = ["white-space: pre-wrap;"],
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.Three, PropertySpacing.Space.None)
                }
            );
        }
    }
}
