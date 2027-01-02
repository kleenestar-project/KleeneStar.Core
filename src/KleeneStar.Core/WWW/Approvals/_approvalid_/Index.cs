using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebScope;
using KleeneStar.Model.Entities;
using System;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebParameter;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using ApprovalApi = KleeneStar.Core.WWW.Api._1_.Approvals.ApprovalApi;

namespace KleeneStar.Core.WWW.Approvals._approvalid_
{
    /// <summary>
    /// Shows an approval: what is to be approved, who asked, and every step with its decisions.
    /// Its headline decides or withdraws it, as the reader may.
    /// </summary>
    /// <remarks>
    /// An approval is reached through its object: whoever cannot read the object is told that there
    /// is no such approval. The page carries the sidebar of the object's workspace
    /// (<see cref="IScopeObjectContext"/>).
    /// </remarks>
    [WebIcon<IconStamp>]
    [Title("kleenestar.core:approval.title")]
    [SegmentGuid<ApprovalIdParameter>]
    [Scope<IScopeGeneral>]
    [Scope<IScopeObjectContext>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeObjectContext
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
            // the route names the approval only; the sidebar finds its workspace through the object
            if (Resolve(renderContext.Request, out var @object) is not null)
            {
                renderContext.Request.AddParameter(new Parameter(ObjectKeyParameter.Key, @object.Key, ParameterScope.Url));

                // and the approval filters and policies of the sidebar through the workspace key
                if (CoreHub.WorkspaceManager.GetWorkspace(@object.WorkspaceId)?.Key is { } key)
                {
                    renderContext.Request.AddParameter(new Parameter(WorkspaceKeyParameter.Key, key, ParameterScope.Url));
                }
            }

            Show(renderContext, visualTree, false);
        }

        /// <summary>
        /// Returns the approval a request names, when the caller may read its object.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="object">The object.</param>
        /// <returns>The approval, or <see langword="null"/>.</returns>
        internal static Approval Resolve(IRequest request, out Model.Entities.Object @object)
        {
            return ApprovalApi.Resolve(new ApprovalApi.Payload { Approval = request.GetParameter<ApprovalIdParameter>()?.Value }, out @object);
        }

        /// <summary>
        /// Says that there is no such approval, or none the reader may see.
        /// </summary>
        /// <param name="visualTree">The visual tree of the page.</param>
        internal static void Missing(VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.AddPrimary(new ControlEmptyState("approval-missing")
            {
                Icon = _ => new IconStamp(),
                Title = _ => "kleenestar.core:approval.missing.title",
                Message = _ => "kleenestar.core:approval.missing.message"
            });
        }

        /// <summary>
        /// Shows the approval of the request.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        /// <param name="preview">Whether the approval is shown beside the list, with a way to its page.</param>
        internal static void Show(IRenderContext renderContext, VisualTreeWebApp visualTree, bool preview)
        {
            var request = renderContext.Request;
            var headline = visualTree.Content.MainPanel.Headline;

            headline.Title = "kleenestar.core:approval.title";

            if (Resolve(request, out var @object) is not { } approval)
            {
                Missing(visualTree);

                return;
            }

            var title = $"{@object.Key} · {approval.PolicyName}";
            var objectUri = ApprovalView.ObjectUri(@object);

            headline.Title = title;
            visualTree.BreadcrumbUri = ApprovalView.Trail(renderContext, @object, request.Uri);

            if (!preview)
            {
                // the list of approvals is the workspace administration's; others go to the object
                var list = ApprovalView.Workspace(request) is { } workspace ? ApprovalView.ApprovalsUri(workspace) : null;
                var back = list ?? objectUri;
                var backLabel = list is null ? @object.Key : "kleenestar.core:approval.tab.approvals";

                headline.AddPrologue(new ControlButtonLink("approval-back")
                {
                    Text = _ => backLabel,
                    Icon = _ => new IconArrowLeft(),
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.Two),
                    BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Secondary),
                    Outline = _ => true,
                    Uri = _ => back
                });
            }
            else
            {
                var full = ApprovalView.ApprovalUri<Index>(approval.Id);

                headline.AddSecondary(new ControlButtonLink("approval-preview-open")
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

            if (CoreHub.ApprovalManager.IsApprover(approval, CoreHub.SessionManager.GetCurrentIdentityId(request)))
            {
                var decide = ApprovalView.ApprovalUri<Decide>(approval.Id);

                headline.AddPrimary(new ControlButtonLink("approval-decide")
                {
                    Text = _ => "kleenestar.core:approval.card.decide",
                    Icon = _ => new IconStamp(),
                    PrimaryAction = _ => new ActionModal("modal-form", decide, TypeModalSize.Large),
                    BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary),
                    Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.Two, PropertySpacing.Space.None, PropertySpacing.Space.None)
                });
            }

            if (ApprovalView.MayCancel(approval, @object, request))
            {
                var cancel = ApprovalView.ApprovalUri<Cancel>(approval.Id);

                headline.More.AddSecondary(new ControlDropdownItemLink("approval-cancel")
                {
                    Text = _ => "kleenestar.core:approval.card.cancel",
                    Icon = _ => new IconBan(),
                    Color = _ => TypeColorText.Danger,
                    PrimaryAction = _ => new ActionModal("modal-form", cancel, TypeModalSize.Small)
                });
            }

            var properties = new ControlDescriptionList("approval-properties") { Horizontal = _ => true };

            void Property(string key, IControl value)
            {
                properties.Add(new ControlDescriptionListItem(null, value) { Term = _ => I18N.Translate(request, $"kleenestar.core:approval.column.{key}") });
            }

            var label = $"{@object.Key} · {@object.Summary}";

            Property("object", new ControlLink() { Text = _ => label, Uri = _ => objectUri });
            Property("state", new ControlNode(ApprovalSheet.State(approval, request)));
            Property("requestedby", ApprovalSheet.Person("approval-requester", approval.RequestedById));
            Property("requested", new ControlNode(ApprovalSheet.Moment(approval.Requested, request)));

            if (approval.Completed is DateTime completed)
            {
                Property("completed", new ControlNode(ApprovalSheet.Moment(completed, request)));
            }

            if (!string.IsNullOrWhiteSpace(approval.Note))
            {
                Property("note", new ControlNode(HtmlNodes.Div("ks-field-multiline", HtmlNodes.Text(ApprovalSheet.Note(approval, renderContext.Request)))));
            }

            // the move after the decision that the workflow refused
            if (!string.IsNullOrWhiteSpace(approval.Outcome))
            {
                Property("outcome", new ControlNode(HtmlNodes.Span("text-danger", HtmlNodes.Text(ApprovalSheet.Outcome(approval, request)))));
            }

            visualTree.Content.MainPanel.AddPrimary(properties);
            visualTree.Content.MainPanel.AddPrimary(ApprovalSheet.Heading("kleenestar.core:approval.progress"));
            visualTree.Content.MainPanel.AddPrimary(new ApprovalProgressControl("approval-progress", approval));
        }
    }
}
