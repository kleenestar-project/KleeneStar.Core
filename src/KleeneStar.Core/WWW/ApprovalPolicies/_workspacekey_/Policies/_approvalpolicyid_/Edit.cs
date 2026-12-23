using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebScope;
using KleeneStar.Core.WebUri;
using System;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_
{
    /// <summary>
    /// Changes an approval policy, step by step (<see cref="ApprovalPolicyWizard"/>). Overview
    /// and policy page open it in a modal.
    /// </summary>
    /// <remarks>
    /// The page is workspace administration (<c>RouteAuthorization</c>, area <c>approvalpolicies</c>).
    /// </remarks>
    [WebIcon<IconPen>]
    [Title("kleenestar.core:approval.policy.edit")]
    [Scope<IScopeGeneral>]
    [Scope<IScopeWorkspaceAdministration>]
    public sealed class Edit : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeWorkspaceAdministration
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Edit()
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
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:approval.policy.edit";

            var policy = Guid.TryParse(renderContext.Request.GetParameter<ApprovalPolicyIdParameter>()?.Value, out var policyId)
                ? CoreHub.ApprovalManager.GetPolicy(policyId)
                : null;

            // a policy of another workspace is not shown here, whatever its address says
            if (workspace is null || policy is null || policy.WorkspaceId != workspace.Id)
            {
                return;
            }

            visualTree.Content.MainPanel.AddPrimary(ApprovalPolicyWizard.Build(workspace, policy, null));
        }
    }
}
