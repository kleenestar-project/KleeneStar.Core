using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebScope;
using KleeneStar.Core.WebUri;
using System;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_
{
    /// <summary>
    /// Confirms the removal of an approval policy.
    /// </summary>
    /// <remarks>
    /// The page is workspace administration (<c>RouteAuthorization</c>, area <c>approvalpolicies</c>).
    /// </remarks>
    [WebIcon<IconTrash>]
    [Title("kleenestar.core:approval.policy.delete.title")]
    [Scope<IScopeGeneral>]
    [Scope<IScopeWorkspaceAdministration>]
    public sealed class Delete : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeWorkspaceAdministration
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Delete()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            var keyParameter = renderContext.Request.GetParameter<WorkspaceKeyParameter>();
            var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(keyParameter?.Value);
            visualTree.BreadcrumbUri = WorkspaceBreadcrumb.For(renderContext, workspace, CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Index>()?.BindParameters(keyParameter), renderContext.Request.Uri);
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:approval.policy.delete.title";

            var policy = Guid.TryParse(renderContext.Request.GetParameter<ApprovalPolicyIdParameter>()?.Value, out var policyId)
                ? CoreHub.ApprovalManager.GetPolicy(policyId)
                : null;

            // a policy of another workspace is not shown here, whatever its address says
            if (workspace is null || policy is null || policy.WorkspaceId != workspace.Id)
            {
                return;
            }

            var name = policy.Name;

            // a dialog takes over the form alone, so what the reader is told belongs into it
            var form = new ControlDataForm("approval-policy-delete-form")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ApprovalPolicies._workspacekey_.Delete>()?.BindParameters(keyParameter)?.ToString()),
                Method = _ => RequestMethod.POST,
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };

            form.Add(new ControlFormItemStaticText() { Text = _ => name, Classes = ["fw-bold"] });
            form.Add(new ControlFormItemStaticText() { Text = _ => "kleenestar.core:approval.policy.delete.description" });
            form.Add(new PresetHiddenInput("approval-policy-delete-id") { Name = _ => "id", Value = _ => policy.Id.ToString() });
            form.AddPrimaryButton(new ControlFormItemButtonSubmit()
            {
                Text = _ => "webexpress.webapp:delete.label",
                Icon = _ => new IconTrash(),
                Color = _ => new PropertyColorButton(TypeColorButton.Danger)
            });
            visualTree.Content.MainPanel.AddPrimary(form);
        }
    }
}
