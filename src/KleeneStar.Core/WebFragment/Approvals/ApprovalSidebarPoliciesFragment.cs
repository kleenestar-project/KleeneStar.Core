using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Approvals
{
    /// <summary>
    /// The policies of the workspace in the sidebar of the approval pages, each a link to its
    /// page, and on a policy's page the way to the approvals, which the overview offers as a tab.
    /// </summary>
    [Section<SectionSidebarPrimary>]
    [Scope<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Approvals.Index>]
    [Scope<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Approvals._approvalid_.Index>]
    [Cache]
    public sealed class ApprovalSidebarPoliciesFragment : FragmentControlSidebarItemLink
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ApprovalSidebarPoliciesFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the policies under their heading.
        /// </summary>
        /// <param name="renderContext">The context for rendering the control.</param>
        /// <param name="visualTree">The visual tree of the page.</param>
        /// <returns>The nodes, or <see langword="null"/> when there is nothing to show.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var request = renderContext?.Request;

            if (ApprovalView.Workspace(request) is not { } workspace || !FragmentContext.Check(request))
            {
                return null;
            }

            var policies = CoreHub.ApprovalManager.GetReachingPolicies(workspace.Id);

            if (policies.Count == 0)
            {
                return null;
            }

            var currentId = Guid.TryParse(request.GetParameter<ApprovalPolicyIdParameter>()?.Value, out var id) ? id : Guid.Empty;
            var nodes = new HtmlList();

            if (currentId != Guid.Empty)
            {
                var approvalsUri = CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Approvals.Index>()?.BindParameters(new WorkspaceKeyParameter(workspace.Key));

                nodes.Add(new ControlSidebarItemLink("approval-sidebar-approvals")
                {
                    Text = _ => "kleenestar.core:approval.tab.approvals",
                    Tooltip = _ => "kleenestar.core:approval.tab.approvals",
                    Icon = _ => new IconListCheck(),
                    Mode = _ => TypeSidebarMode.Icon,
                    Uri = _ => approvalsUri
                }.Render(renderContext, visualTree));
            }

            nodes.Add(new ControlSidebarItemHeader("approval-sidebar-policies")
            {
                Text = _ => "kleenestar.core:approval.tab.policies"
            }.Render(renderContext, visualTree));

            foreach (var policy in policies)
            {
                var uri = ApprovalView.PolicyUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_.Index>(policy.Id, request);
                var name = policy.Name;
                var active = policy.State == ApprovalPolicyState.Active;

                nodes.Add(new ControlSidebarItemLink($"approval-sidebar-policy-{policy.Id}")
                {
                    Text = _ => name,
                    Tooltip = _ => name,
                    Icon = _ => active ? new IconStamp() : new IconCirclePause(),
                    Mode = _ => TypeSidebarMode.Icon,
                    Uri = _ => uri,
                    Active = _ => policy.Id == currentId ? TypeActive.Active : TypeActive.None
                }.Render(renderContext, visualTree));
            }

            return nodes;
        }
    }
}
