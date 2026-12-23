using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebScope;
using KleeneStar.Core.WebUri;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_
{
    /// <summary>
    /// The approval policies of a workspace: search, filters in the sidebar, table or list with
    /// the policy beside it, pager (<see cref="ApprovalView"/>). The approvals under way are the
    /// tab beside them (<see cref="Approvals.Index"/>).
    /// </summary>
    /// <remarks>
    /// The page is workspace administration (<c>RouteAuthorization</c>, area <c>approvalpolicies</c>).
    /// Without a policy the page explains what one does; the templates to start from are in the menu
    /// of the add button.
    /// </remarks>
    [WebIcon<IconStamp>]
    [Title("kleenestar.core:approval.manage.title")]
    [Description("kleenestar.core:approval.manage.description")]
    [WorkspaceKeySegment]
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
            visualTree.BreadcrumbUri = WorkspaceBreadcrumb.For(renderContext, workspace, CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Index>()?.BindParameters(keyParameter));
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:approval.manage.title";

            if (workspace is null)
            {
                return;
            }

            visualTree.Content.MainPanel.Headline.AddPrimary(AddButton(keyParameter));
            visualTree.Content.MainPanel.AddPreferences(ApprovalView.Tabs(renderContext, workspace, false));

            if (CoreHub.ApprovalManager.GetReachingPolicies(workspace.Id).Count == 0)
            {
                Empty(visualTree);

                return;
            }

            visualTree.Content.MainPanel.AddPrimary(ApprovalView.PolicyView());
        }

        /// <summary>
        /// Returns the button that opens the policy wizard, with the templates in its menu.
        /// </summary>
        /// <param name="keyParameter">The workspace.</param>
        /// <returns>The button.</returns>
        private static ControlSplitButton AddButton(WorkspaceKeyParameter keyParameter)
        {
            var addUri = CoreHub.GetUri<Add>()?.BindParameters(keyParameter);
            var button = new ControlSplitButtonLink("approval-policy-add")
            {
                Text = _ => "kleenestar.core:approval.policy.add",
                Icon = _ => new IconPlus(),
                PrimaryAction = _ => new ActionModal("modal-form", addUri, TypeModalSize.ExtraLarge),
                BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary)
            };

            button.AddHeader("kleenestar.core:approval.template.heading");

            foreach (var template in ApprovalTemplates.All)
            {
                var uri = TemplateUri(template, keyParameter);

                button.Add(new ControlSplitButtonItemLink($"approval-policy-add-{template.Key}")
                {
                    Text = _ => template.Label,
                    Icon = _ => new IconStamp(),
                    PrimaryAction = _ => new ActionModal("modal-form", uri, TypeModalSize.ExtraLarge)
                });
            }

            return button;
        }

        /// <summary>
        /// Shows what the page is for.
        /// </summary>
        /// <param name="visualTree">The visual tree of the page.</param>
        private static void Empty(VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.AddPrimary(new ControlEmptyState("approval-policy-empty")
            {
                Icon = _ => new IconStamp(),
                Title = _ => "kleenestar.core:approval.policy.empty",
                Message = _ => "kleenestar.core:approval.manage.description"
            });
        }

        /// <summary>
        /// Returns the address of the wizard starting from a template.
        /// </summary>
        /// <param name="template">The template.</param>
        /// <param name="keyParameter">The workspace.</param>
        /// <returns>The address.</returns>
        private static IUri TemplateUri(ApprovalTemplate template, WorkspaceKeyParameter keyParameter)
        {
            return CoreHub.GetUri<Templates._approvaltemplate_.Index>()?
                .BindParameters(keyParameter)?
                .BindParameters(new ApprovalTemplateParameter(template.Key));
        }
    }
}
