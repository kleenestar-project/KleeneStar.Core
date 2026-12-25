using KleeneStar.Core.WebApproval;
using System;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Approvals
{
    /// <summary>
    /// The filters of the approval pages in the sidebar: active and disabled policies on the
    /// overview; on the approvals tab those that await the reader, the overdue ones and one entry
    /// per state.
    /// </summary>
    /// <remarks>
    /// The entries are filter actions of one exclusive group, which table and list receive
    /// through their filter binding. A state has the colour it has in the table.
    /// </remarks>
    [Section<SectionSidebarPreferences>]
    [Scope<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Approvals.Index>]
    [Scope<global::KleeneStar.Core.WWW.Approvals._approvalid_.Index>]
    [Order(100)]
    [Cache]
    public sealed class ApprovalSidebarFilterFragment : FragmentControlSidebarItemLink
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ApprovalSidebarFilterFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the entry that lifts the filter and one per filter of the page.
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

            // the page of one approval has no table: its entries lead to the list, and the script
            // kleenestar.core.approval.filter.js remembers the choice for it
            if (ApprovalView.IsApprovalPage(renderContext))
            {
                return Links(renderContext, visualTree, ApprovalView.ApprovalsUri(workspace));
            }

            var approvals = request.Uri?.ToString()?.Split('?')[0].TrimEnd('/').EndsWith("/approvals", StringComparison.OrdinalIgnoreCase) == true;

            // without a policy the overview has no table to filter
            if (!approvals && CoreHub.ApprovalManager.GetReachingPolicies(workspace.Id).Count == 0)
            {
                return null;
            }

            var group = approvals ? "approval-approvals" : "approval-policies";
            var nodes = new HtmlList();

            nodes.Add(new ControlSidebarItemLink($"{group}-all")
            {
                Text = _ => approvals ? "kleenestar.core:approval.filter.approvals.all" : "kleenestar.core:approval.filter.policies.all",
                PrimaryAction = _ => new ActionFilterReset() { Exclusive = true, Group = group }
            }.Render(renderContext, visualTree));

            foreach (var (id, label, icon, color) in approvals ? ApprovalView.ApprovalFilters : ApprovalView.PolicyFilters)
            {
                nodes.Add(new ControlSidebarItemLink(id)
                {
                    Text = _ => label,
                    Tooltip = _ => label,
                    Icon = _ => icon,
                    Color = _ => new PropertyColorText(color),
                    PrimaryAction = _ => new ActionFilter() { Exclusive = true, Group = group }
                }.Render(renderContext, visualTree));
            }

            return nodes;
        }

        /// <summary>
        /// Renders the approval filters as links to the list.
        /// </summary>
        /// <param name="renderContext">The context of the page.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <param name="list">The address of the approvals of the workspace.</param>
        /// <returns>The links.</returns>
        private static HtmlList Links(IRenderControlContext renderContext, IVisualTreeControl visualTree, IUri list)
        {
            var nodes = new HtmlList();

            nodes.Add(new ControlSidebarItemLink("ks-approval-go-all")
            {
                Text = _ => "kleenestar.core:approval.filter.approvals.all",
                Uri = _ => list
            }.Render(renderContext, visualTree));

            foreach (var (id, label, icon, color) in ApprovalView.ApprovalFilters)
            {
                nodes.Add(new ControlSidebarItemLink($"ks-approval-go-{id}")
                {
                    Text = _ => label,
                    Tooltip = _ => label,
                    Icon = _ => icon,
                    Color = _ => new PropertyColorText(color),
                    Uri = _ => list
                }.Render(renderContext, visualTree));
            }

            return nodes;
        }
    }
}
