using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebScope;
using KleeneStar.Core.WebUri;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Templates._approvaltemplate_
{
    /// <summary>
    /// Creates an approval policy of the workspace from a template
    /// (<see cref="ApprovalTemplates"/>). The overview opens it in a modal.
    /// </summary>
    /// <remarks>
    /// The page is workspace administration (<c>RouteAuthorization</c>, area <c>approvalpolicies</c>).
    /// </remarks>
    [WebIcon<IconPlus>]
    [Title("kleenestar.core:approval.policy.add")]
    [SegmentString<ApprovalTemplateParameter>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeWorkspaceAdministration>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeWorkspaceAdministration
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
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
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:approval.policy.add";

            if (workspace is null)
            {
                return;
            }

            var template = ApprovalTemplates.Get(renderContext.Request.GetParameter<ApprovalTemplateParameter>()?.Value);

            visualTree.Content.MainPanel.AddPrimary(ApprovalPolicyWizard.Build(workspace, null, template));
        }
    }
}
