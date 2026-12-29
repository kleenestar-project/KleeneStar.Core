using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// The approvals of an object: the latest ones with their state and the step they
    /// await, and the ways on - deciding for an approver, withdrawing for the requester or an
    /// administrator, requesting one for whoever may change the object.
    /// </summary>
    /// <remarks>
    /// It renders only for an object that has approvals or for which one can be requested. Every
    /// way on opens a dialog, after which the page shows the new state.
    /// Issues and assets show it among their properties; documents and blogs have no property
    /// column and show the same section in the dock at the foot of the page
    /// (<see cref="ObjectCommentDockFragment"/>).
    /// </remarks>
    [Section<SectionPropertyPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Issue._objectkey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Asset._objectkey_.Index>]
    [Scope<global::KleeneStar.Core.WebScope.IScopeObjectKindDetail>]
    [Order(3)]
    [Cache]
    public sealed class ObjectPropertyApprovalCardFragment : FragmentControlPanel
    {
        /// <summary>
        /// The most approvals the card shows.
        /// </summary>
        private const int ApprovalCount = 3;

        private readonly IObjectManager _objectManager;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The fragment context.</param>
        /// <param name="objectManager">The object manager resolving the URL-bound object key.</param>
        public ObjectPropertyApprovalCardFragment(IFragmentContext fragmentContext, IObjectManager objectManager)
            : base(fragmentContext)
        {
            _objectManager = objectManager;

            Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.Three);
        }

        /// <summary>
        /// Renders the card, or nothing when approvals do not concern the object.
        /// </summary>
        /// <param name="renderContext">The context in which the fragment is rendered.</param>
        /// <param name="visualTree">The visual tree used for rendering the fragment.</param>
        /// <returns>An HTML node representing the rendered fragment, or <c>null</c>.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var request = renderContext?.Request;
            var @object = _objectManager.GetObjectByKey(request?.GetParameter<ObjectKeyParameter>());

            if (@object is null || Section(@object, request, false) is not { } section)
            {
                return null;
            }

            // the section belongs to the request and is never added to the fragment: it is cached,
            // so one instance serves every request, several of them at once
            return Render(renderContext, visualTree, [section]);
        }

        /// <summary>
        /// Returns the section with the approvals of an object.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="request">The request.</param>
        /// <param name="docked">
        /// Whether the section stands in the dock at the foot of the page: it is folded then, says how
        /// many approvals there are, and stands open only for a caller who has to decide.
        /// </param>
        /// <returns>The section, or <see langword="null"/> when approvals do not concern the object.</returns>
        internal static ControlSection Section(Model.Entities.Object @object, IRequest request, bool docked)
        {
            var approvals = CoreHub.ApprovalManager.GetApprovals(@object.Id);
            var requestable = ContentAuthorization.MayWrite(@object, request) ? ApprovalView.Requestable(@object) : [];

            if (approvals.Count == 0 && requestable.Count == 0)
            {
                return null;
            }

            // the browser remembers per id whether a section is folded, so the dock has its own
            var section = new ControlSection(docked ? "object-approvals-dock-section" : "object-approvals-section")
            {
                Header = _ => "kleenestar.core:approval.card.label",
                HeaderIcon = _ => new IconStamp(),
                Layout = _ => TypeLayoutSection.Rule
            };

            if (docked)
            {
                var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);
                var awaited = approvals.Take(ApprovalCount).Any(x => CoreHub.ApprovalManager.IsApprover(x, identityId));

                section.Expanded = _ => awaited;
                section.Badge = _ => approvals.Count.ToString(CultureInfo.InvariantCulture);
            }

            foreach (var approval in approvals.Take(ApprovalCount))
            {
                section.Add(Entry(approval, @object, request));
            }

            if (approvals.Count == 0)
            {
                section.Add(new ControlText()
                {
                    Text = _ => "kleenestar.core:approval.card.none",
                    Format = _ => TypeFormatText.Small,
                    TextColor = _ => new PropertyColorText(TypeColorText.Secondary)
                });
            }

            if (requestable.Count > 0)
            {
                var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.ApprovalRequest._objectkey_.Index>()?.BindParameters(new ObjectKeyParameter(@object.Key));

                section.Add(Button("object-approval-request", "kleenestar.core:approval.request.submit", new IconPaperPlane(), uri, TypeModalSize.Large, TypeColorButton.Secondary));
            }

            return section;
        }

        /// <summary>
        /// Returns what the card says about an approval: its policy, linking to its course, the
        /// state, the step awaited, and the caller's ways on.
        /// </summary>
        /// <param name="approval">The approval with its decisions.</param>
        /// <param name="object">The object.</param>
        /// <param name="request">The request.</param>
        /// <returns>The panel.</returns>
        private static ControlPanel Entry(Approval approval, Model.Entities.Object @object, IRequest request)
        {
            string Translate(string key) => I18N.Translate(request, key);

            var steps = CoreHub.ApprovalManager.StepsOf(approval);
            var page = ApprovalView.ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Index>(approval.Id)?.ToString();
            var panel = new ControlPanel($"object-approval-{approval.Id:N}")
            {
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.Three)
            };

            panel.Add(new ControlNode(ApprovalSheet.Line
            (
                HtmlNodes.Link("wx-link fw-semibold", page, HtmlNodes.Text(approval.PolicyName)),
                ApprovalSheet.State(approval, request)
            )));

            if (ApprovalView.CurrentStep(approval) is { } step)
            {
                var overdue = ApprovalView.IsOverdue(approval);

                panel.Add(new ControlNode(HtmlNodes.Div("small text-muted mt-1", HtmlNodes.Text(string.Format(Translate("kleenestar.core:approval.card.awaiting"), approval.CurrentStep + 1, steps.Count, step.Name, ApprovalSheet.Approvers(step))))));

                if (ApprovalView.DueOf(approval) is DateTime due)
                {
                    panel.Add(new ControlNode(HtmlNodes.Div(overdue ? "small text-danger" : "small text-muted", HtmlNodes.Text
                    (
                        string.Format(Translate(overdue ? "kleenestar.core:approval.step.overdue" : "kleenestar.core:approval.step.due"), ApprovalSheet.MomentText(due, request))
                    ))));
                }
            }

            // why it was rejected, or why the workflow did not follow the decision
            var rejection = approval.Decisions.LastOrDefault(x => x.Verdict == ApprovalVerdict.Reject)?.Reason;

            foreach (var text in new[] { rejection, ApprovalSheet.Outcome(approval, request) }.Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                panel.Add(new ControlNode(HtmlNodes.Div("small text-danger mt-1", HtmlNodes.Text(text))));
            }

            if (CoreHub.ApprovalManager.IsApprover(approval, CoreHub.SessionManager.GetCurrentIdentityId(request)))
            {
                panel.Add(Button($"object-approval-decide-{approval.Id:N}", "kleenestar.core:approval.card.decide", new IconStamp(), ApprovalView.ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Decide>(approval.Id), TypeModalSize.Large, TypeColorButton.Primary));
            }

            if (ApprovalView.MayCancel(approval, @object, request))
            {
                panel.Add(Button($"object-approval-cancel-{approval.Id:N}", "kleenestar.core:approval.card.cancel", new IconBan(), ApprovalView.ApprovalUri<global::KleeneStar.Core.WWW.Approvals._approvalid_.Cancel>(approval.Id), TypeModalSize.Small, TypeColorButton.Secondary));
            }

            return panel;
        }

        /// <summary>
        /// Returns a small button that opens a dialog.
        /// </summary>
        /// <param name="id">The id.</param>
        /// <param name="text">The i18n key of the text.</param>
        /// <param name="icon">The icon.</param>
        /// <param name="uri">The address of the dialog.</param>
        /// <param name="size">The size of the dialog.</param>
        /// <param name="color">The colour; the primary one is filled.</param>
        /// <returns>The button.</returns>
        private static ControlButtonLink Button(string id, string text, IIcon icon, IUri uri, TypeModalSize size, TypeColorButton color)
        {
            return new ControlButtonLink(id)
            {
                Text = _ => text,
                Icon = _ => icon,
                PrimaryAction = _ => new ActionModal("modal-form", uri, size),
                BackgroundColor = _ => new PropertyColorButton(color),
                Outline = _ => color != TypeColorButton.Primary,
                Size = _ => TypeSizeButton.Small,
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.Two, PropertySpacing.Space.Two, PropertySpacing.Space.None)
            };
        }
    }
}
