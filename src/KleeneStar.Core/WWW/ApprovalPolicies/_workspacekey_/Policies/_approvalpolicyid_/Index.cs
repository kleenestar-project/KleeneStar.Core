using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebScope;
using KleeneStar.Core.WebUri;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Policies._approvalpolicyid_
{
    /// <summary>
    /// Shows an approval policy: what it approves, the steps with their approvers, what the
    /// workflow does around it, and the latest approvals under it.
    /// </summary>
    /// <remarks>
    /// The page is workspace administration (<c>RouteAuthorization</c>, area <c>approvalpolicies</c>).
    /// The overview's list view shows the same beside the list (<see cref="Preview"/>).
    /// </remarks>
    [WebIcon<IconStamp>]
    [Title("kleenestar.core:approval.policy.title")]
    [SegmentGuid<ApprovalPolicyIdParameter>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeWorkspaceAdministration>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeWorkspaceAdministration
    {
        /// <summary>
        /// The most approvals the page lists; the approvals tab holds them all.
        /// </summary>
        private const int ApprovalCount = 10;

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
            Show(renderContext, visualTree, false);
        }

        /// <summary>
        /// Shows the policy of the request.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        /// <param name="preview">Whether the policy is shown beside the list, with a way to its page.</param>
        internal static void Show(IRenderContext renderContext, VisualTreeWebApp visualTree, bool preview)
        {
            var request = renderContext.Request;
            var headline = visualTree.Content.MainPanel.Headline;
            var keyParameter = renderContext.Request.GetParameter<WorkspaceKeyParameter>();
            var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(keyParameter?.Value);
            var overview = CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalPolicies._workspacekey_.Index>()?.BindParameters(keyParameter);

            string Translate(string key) => I18N.Translate(request, key);

            visualTree.BreadcrumbUri = WorkspaceBreadcrumb.For(renderContext, workspace, overview, request.Uri);
            headline.Title = "kleenestar.core:approval.policy.title";

            if (!preview)
            {
                headline.AddPrologue(new ControlButtonLink("approval-policy-back")
                {
                    Text = _ => "kleenestar.core:approval.back",
                    Icon = _ => new IconArrowLeft(),
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two),
                    BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Secondary),
                    Outline = _ => true,
                    Uri = _ => overview
                });
            }

            var policy = Guid.TryParse(renderContext.Request.GetParameter<ApprovalPolicyIdParameter>()?.Value, out var policyId)
                ? CoreHub.ApprovalManager.GetPolicy(policyId)
                : null;

            // a policy that does not reach the workspace is not shown here, whatever its address says
            if (workspace is null || policy is null || !CoreHub.ApprovalManager.GetReachingPolicies(workspace.Id).Any(x => x.Id == policy.Id))
            {
                return;
            }

            var name = policy.Name;

            headline.Title = name;
            Actions(visualTree, policy, request, preview, policy.WorkspaceId == workspace.Id);

            if (!ProseText.IsEmpty(policy.Description))
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlNode(HtmlNodes.Div("mb-3", ProseText.ToNodes(policy.Description))));
            }

            var properties = new ControlDescriptionList("approval-policy-properties") { Horizontal = _ => true };

            void Property(string key, IHtmlNode value)
            {
                properties.Add(new ControlDescriptionListItem(null, new ControlNode(value)) { Term = _ => Translate($"kleenestar.core:approval.policy.{key}") });
            }

            Property("state", ApprovalSheet.State(policy, request));
            Property("class", ApprovalSheet.Class(policy.ClassId));
            Property("inheritance", ApprovalSheet.Line(ApprovalSheet.Icon(ChoiceIcon.Modifier()), HtmlNodes.Text(ApprovalSheet.Inheritance(policy, workspace.Id, request))));
            Property("request", ApprovalSheet.Status(policy.RequestStatusId, "kleenestar.core:approval.wizard.workflow.request.none", request));
            Property("approved", ApprovalSheet.Status(policy.ApprovedStatusId, "kleenestar.core:approval.wizard.workflow.outcome.none", request));
            Property("rejected", ApprovalSheet.Status(policy.RejectedStatusId, "kleenestar.core:approval.wizard.workflow.outcome.none", request));

            var decisive = (policy.DecisiveFieldIds ?? []).Select(CoreHub.FieldManager.GetField).Where(x => x is not null).Concat(ApprovalSteps.FieldsOf(policy.Steps, policy.ClassId)).DistinctBy(x => x.Id).ToList();

            if (decisive.Count > 0)
            {
                var names = decisive.Select(x => ApprovalSheet.Chip(x.DisplayName ?? x.Name, "secondary"));

                Property("decisive", HtmlNodes.Div("d-flex flex-wrap gap-2", names));
            }

            Property("self", HtmlNodes.Span(null, HtmlNodes.Text(Translate($"kleenestar.core:approval.policy.self.{(policy.AllowSelfApproval ? "yes" : "no")}"))));
            Property("updated", ApprovalSheet.Moment(policy.Updated, request));

            visualTree.Content.MainPanel.AddPrimary(properties);
            visualTree.Content.MainPanel.AddPrimary(ApprovalSheet.Heading("kleenestar.core:approval.policy.steps"));
            visualTree.Content.MainPanel.AddPrimary(new ApprovalStepsControl("approval-policy-steps-view", policy.Steps, policy.ClassId));

            Latest(visualTree, workspace, policy, request);
        }

        /// <summary>
        /// Adds the actions of the headline: change and delete the policy, or open its page. An
        /// inherited policy is changed in its own workspace.
        /// </summary>
        /// <param name="visualTree">The page.</param>
        /// <param name="policy">The policy.</param>
        /// <param name="request">The request.</param>
        /// <param name="preview">Whether the page is the preview beside the list.</param>
        /// <param name="own">Whether the policy belongs to the workspace it is shown in.</param>
        private static void Actions(VisualTreeWebApp visualTree, ApprovalPolicy policy, WebExpress.WebCore.WebMessage.IRequest request, bool preview, bool own)
        {
            var headline = visualTree.Content.MainPanel.Headline;
            var edit = ApprovalView.PolicyUri<Edit>(policy.Id, request);
            var delete = ApprovalView.PolicyUri<Delete>(policy.Id, request);

            if (preview)
            {
                var full = ApprovalView.PolicyUri<Index>(policy.Id, request);

                headline.AddSecondary(new ControlButtonLink("approval-policy-preview-open")
                {
                    Text = _ => "kleenestar.core:object.preview.open.label",
                    Tooltip = _ => "kleenestar.core:object.preview.open.label",
                    Icon = _ => new IconArrowUpRightFromSquare(),
                    Uri = _ => full,
                    Outline = _ => true,
                    Size = _ => TypeSizeButton.Small,
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two, PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.None)
                });
            }

            if (!own)
            {
                return;
            }

            headline.More.AddPrimary(new ControlDropdownItemLink("approval-policy-edit")
            {
                Text = _ => "webexpress.webapp:edit.label",
                Icon = _ => new IconPen(),
                PrimaryAction = _ => new ActionModal("modal-form", edit, TypeModalSize.ExtraLarge)
            });
            headline.More.AddSecondary(new ControlDropdownItemLink("approval-policy-delete")
            {
                Text = _ => "webexpress.webapp:delete.label",
                Icon = _ => new IconTrash(),
                Color = _ => TypeColorText.Danger,
                PrimaryAction = _ => new ActionModal("modal-form", delete, TypeModalSize.Small)
            });
        }

        /// <summary>
        /// Adds the latest approvals under the policy, each linking to its course.
        /// </summary>
        /// <param name="visualTree">The page.</param>
        /// <param name="workspace">The workspace the policy is shown in.</param>
        /// <param name="policy">The policy.</param>
        /// <param name="request">The request.</param>
        private static void Latest(VisualTreeWebApp visualTree, Workspace workspace, ApprovalPolicy policy, WebExpress.WebCore.WebMessage.IRequest request)
        {
            string Translate(string key) => I18N.Translate(request, key);

            using var context = ModelHub.CreateDbContext();

            // the policy's own page shows the approvals of every workspace it reaches
            var approvals = (policy.WorkspaceId == workspace.Id ? ApprovalView.Approvals(context, policy) : ApprovalView.Approvals(context, workspace))
                .Where(x => x.PolicyId == policy.Id)
                .OrderByDescending(x => x.Requested)
                .Take(ApprovalCount)
                .ToList();

            visualTree.Content.MainPanel.AddPrimary(ApprovalSheet.Heading("kleenestar.core:approval.tab.approvals"));

            if (approvals.Count == 0)
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlText()
                {
                    Text = _ => "kleenestar.core:approval.policy.approvals.none",
                    TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
                });

                return;
            }

            var table = new ControlTable() { Striped = _ => TypeStripedTable.Row }.AddColumns
            (
                TableTemplates.PageColumn(Translate("kleenestar.core:approval.column.object")),
                TableTemplates.PageColumn(Translate("kleenestar.core:approval.policy.state")),
                TableTemplates.PageColumn(Translate("kleenestar.core:approval.column.requestedby")),
                TableTemplates.PageColumn(Translate("kleenestar.core:approval.column.requested"))
            );

            foreach (var approval in approvals)
            {
                var @object = CoreHub.ObjectManager.GetObject(approval.ObjectId);
                var label = $"{@object?.Key} · {@object?.Summary}";
                var uri = ApprovalView.ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Index>(approval.Id);

                table.AddRow
                (
                    new ControlTableCellPanel().Add(new ControlLink() { Text = _ => label, Uri = _ => uri }),
                    new ControlTableCellPanel().Add(new ControlNode(ApprovalSheet.State(approval, request))),
                    new ControlTableCellPanel().Add(ApprovalSheet.Person($"approval-requester-{approval.Id:N}", approval.RequestedById)),
                    new ControlTableCellPanel().Add(new ControlNode(ApprovalSheet.Moment(approval.Requested, request)))
                );
            }

            visualTree.Content.MainPanel.AddPrimary(table);
        }
    }
}
