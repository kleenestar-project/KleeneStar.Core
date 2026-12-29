using WebExpress.WebCore.WebMessage;
using WebExpress.WebApp.WebData;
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
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebPortal
{
    /// <summary>
    /// What the pages of the service request maintenance share.
    /// </summary>
    internal static class ServiceRequestForms
    {
        /// <summary>
        /// Refuses a caller who maintains no service requests and returns the caller otherwise.
        /// </summary>
        /// <param name="renderContext">The context of the page.</param>
        /// <param name="manager">The portal manager.</param>
        /// <returns>The caller.</returns>
        /// <exception cref="WebExpress.WebCore.WebMessage.ForbiddenException">The caller is refused.</exception>
        public static Guid Demand(IRenderContext renderContext, IServicePortalManager manager)
        {
            var caller = CoreHub.SessionManager.GetCurrentIdentityId(renderContext.Request);

            if (manager.GetServiceRequestClasses(caller).Count == 0)
            {
                throw PageAuthorization.Refuse();
            }

            return caller;
        }

        /// <summary>
        /// Reads the id of the service request the route names.
        /// </summary>
        /// <param name="renderContext">The context of the page.</param>
        /// <returns>The id, or <see cref="Guid.Empty"/>.</returns>
        public static Guid Id(IRenderContext renderContext)
        {
            return Guid.TryParse(renderContext.Request.GetParameter<TemplateIdParameter>()?.Value, out var id) ? id : Guid.Empty;
        }

        /// <summary>
        /// Adds the form that creates or changes a service request.
        /// </summary>
        /// <param name="renderContext">The context of the page.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <param name="manager">The portal manager.</param>
        /// <param name="caller">The caller.</param>
        /// <param name="item">The service request to change, or <see langword="null"/>.</param>
        public static void AddForm(IRenderContext renderContext, VisualTreeWebApp visualTree, IServicePortalManager manager, Guid caller, ServiceRequest item, bool copy = false)
        {
            var classes = manager.GetServiceRequestClasses(caller);
            var endpoint = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServiceRequests.Index>();

            if (copy)
            {
                endpoint = endpoint?.Add(new UriQuery("copy", "true"));
            }

            var title = copy ? "kleenestar.core:servicerequest.copy.title" : item is null ? "kleenestar.core:servicerequest.add" : "kleenestar.core:servicerequest.edit.title";
            var general = Page("general", "portal-servicerequest-name");
            var issue = Page("issue", null);
            var request = Page("form", null);

            general.Add(new PortalFormTitle(null, title));
            general.Add(new PresetHiddenInput("portal-servicerequest-id")
            {
                Name = _ => "id",
                Value = _ => copy ? string.Empty : item?.Id.ToString() ?? string.Empty
            });
            general.Add(new PresetHiddenInput("portal-servicerequest-copyof")
            {
                Name = _ => "copyOf",
                Value = _ => copy ? item.Id.ToString() : string.Empty
            });

            var type = new PresetInputSelection("portal-servicerequest-class", (item?.ClassId ?? classes[0].Id).ToString())
            {
                Name = _ => "classId",
                Label = _ => "kleenestar.core:servicerequest.requesttype",
                Required = _ => true,
                StickySelection = _ => true
            };

            foreach (var cls in classes)
            {
                // a class name is unique per workspace only
                var text = $"{cls.Name} · {CoreHub.WorkspaceManager.GetWorkspace(cls.WorkspaceId)?.Name}";

                type.Add(new ControlFormItemInputSelectionItem(cls.Id.ToString()) { Text = _ => text });
            }

            general.Add(type);

            var portal = new PresetInputSelection("portal-servicerequest-portal", item is null ? string.Empty : string.Join(";", item.PortalIds))
            {
                Name = _ => "portalIds",
                Label = _ => "kleenestar.core:servicerequest.portal",
                Placeholder = _ => "kleenestar.core:servicerequest.portal.all",
                MultiSelect = _ => true
            };

            foreach (var entry in CoreHub.ServicePortalManager.GetServicePortals())
            {
                portal.Add(new ControlFormItemInputSelectionItem(entry.Id.ToString()) { Text = _ => entry.Name, Icon = _ => entry.Icon });
            }

            general.Add(portal);
            general.Add(new ControlFormItemInputText("portal-servicerequest-name")
            {
                Name = _ => "name",
                Label = _ => "kleenestar.core:servicerequest.name",
                Required = _ => true,
                MaxLength = _ => 64
            });
            general.Add(PortalFields.Icon("portal-servicerequest-icon"));
            general.Add(PortalFields.Editor("portal-servicerequest-description", "description", "kleenestar.core:servicerequest.description"));
            issue.Add(new ControlFormItemInputText("portal-servicerequest-summary")
            {
                Name = _ => "summary",
                Label = _ => "kleenestar.core:servicerequest.summary",
                MaxLength = _ => 256
            });
            issue.Add(PortalFields.Editor("portal-servicerequest-details", "details", "kleenestar.core:servicerequest.details"));

            var priority = new PresetInputSelection("portal-servicerequest-priority", item?.Priority ?? string.Empty)
            {
                Name = _ => "priority",
                Label = _ => "kleenestar.core:servicerequest.priority"
            };

            foreach (var level in classes.SelectMany(x => ServicePortalManager.GetPriorities(x.Id)).DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
            {
                priority.Add(PortalPriorities.Item(level));
            }

            issue.Add(priority);

            general.Add(PortalFields.State("portal-servicerequest-active", item is null || item.Active));

            request.Add(new PortalFormInput("portal-servicerequest-fields")
            {
                Name = _ => "form",
                Endpoint = CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServiceRequests.Fields>()?.ToString(),
                ServiceRequestId = item?.Id,
                ClassId = item?.ClassId ?? classes[0].Id
            });

            var wizard = new ControlDataWizard("portal-servicerequest-wizard")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(endpoint?.ToString()),
                ItemId = _ => item?.Id.ToString(),
                Mode = _ => item is null ? TypeRestFormMode.Add : TypeRestFormMode.Edit,
                Method = _ => RequestMethod.POST,
                FinishLabel = _ => "kleenestar.core:servicerequest.save",
                FinishIcon = _ => new IconCheck(),
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };

            wizard.Add(general, issue, request);
            visualTree.Title = title;
            visualTree.Content.MainPanel.AddPrimary(wizard);
        }

        /// <summary>
        /// Creates a step of the service request wizard.
        /// </summary>
        /// <param name="step">The name of the step.</param>
        /// <param name="summary">The input whose value sums the step up, or null.</param>
        /// <returns>The page.</returns>
        private static ControlDataWizardPage Page(string step, string summary)
        {
            var page = new ControlDataWizardPage("portal-servicerequest-step-" + step)
            {
                Title = _ => $"kleenestar.core:servicerequest.wizard.{step}.title",
                Subtitle = _ => $"kleenestar.core:servicerequest.wizard.{step}.subtitle"
            };

            if (summary is not null)
            {
                page.SummarySource = _ => "name";
            }

            return page;
        }
    }
}
