using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebApproval
{
    /// <summary>
    /// The read-only display of policies and approvals, each value by its type: states as
    /// coloured chips, a class with its picture, people with their avatar, a condition as code.
    /// </summary>
    internal static class ApprovalSheet
    {
        /// <summary>
        /// Returns a row of nodes that wraps.
        /// </summary>
        /// <param name="nodes">The nodes.</param>
        /// <returns>The row.</returns>
        public static HtmlElement Line(params IHtmlNode[] nodes)
        {
            return HtmlNodes.Div("d-flex flex-wrap align-items-center gap-2", nodes);
        }

        /// <summary>
        /// Returns a chip, an icon or a picture before its text.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="tone">The tone: <c>tag</c>, <c>success</c>, <c>danger</c>, <c>warning</c>, <c>primary</c> or <c>secondary</c>.</param>
        /// <param name="symbol">The icon or picture, or <see langword="null"/>.</param>
        /// <returns>The chip.</returns>
        public static HtmlElement Chip(string text, string tone, IHtmlNode symbol = null)
        {
            var chip = HtmlNodes.Span($"ks-field-chip ks-field-chip-{tone}", symbol, HtmlNodes.Text(text));

            // the sheet names no tone for these two
            return tone switch
            {
                "danger" => chip.With("style", "--ks-chip-color:var(--wx-danger)"),
                "warning" => chip.With("style", "--ks-chip-color:var(--wx-warning-text-emphasis)"),
                _ => chip
            };
        }

        /// <summary>
        /// Returns an icon that decorates the text beside it.
        /// </summary>
        /// <param name="icon">The icon.</param>
        /// <returns>The node.</returns>
        public static IHtmlNode Icon(IIcon icon)
        {
            return new HtmlElementTextSemanticsI() { Class = (icon as Icon)?.Class }.With("aria-hidden", "true");
        }

        /// <summary>
        /// Returns the state of an approval as a chip.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <param name="request">The request, for the reader's language.</param>
        /// <returns>The chip.</returns>
        public static IHtmlNode State(Approval approval, IRequest request)
        {
            return Chip(I18N.Translate(request, ApprovalView.StateKey(approval.State)), ApprovalView.ColorOf(approval.State).ToString().ToLowerInvariant(), Icon(ChoiceIcon.Of(approval.State)));
        }

        /// <summary>
        /// Returns the state of a policy as a chip.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <param name="request">The request, for the reader's language.</param>
        /// <returns>The chip.</returns>
        public static IHtmlNode State(ApprovalPolicy policy, IRequest request)
        {
            var active = policy.State == ApprovalPolicyState.Active;

            return Chip(I18N.Translate(request, $"kleenestar.core:approval.policy.state.{(active ? "active" : "disabled")}"), active ? "success" : "danger", Icon(ChoiceIcon.Of(policy.State)));
        }

        /// <summary>
        /// Returns how a policy is inherited: where it comes from, or how far it reaches.
        /// </summary>
        /// <param name="policy">The policy.</param>
        /// <param name="workspaceId">The workspace it is shown in.</param>
        /// <param name="request">The request, for the reader's language.</param>
        /// <returns>The text.</returns>
        public static string Inheritance(ApprovalPolicy policy, Guid? workspaceId, IRequest request)
        {
            return policy.WorkspaceId == workspaceId
                ? I18N.Translate(request, $"kleenestar.core:accessmodifier.{policy.AccessModifier.ToString().ToLowerInvariant()}.label")
                : string.Format(I18N.Translate(request, "kleenestar.core:approval.policy.inherited.from"), CoreHub.WorkspaceManager.GetWorkspace(policy.WorkspaceId)?.Name);
        }

        /// <summary>
        /// Returns a class as a link with its picture.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <returns>The node.</returns>
        public static IHtmlNode Class(Guid classId)
        {
            var @class = CoreHub.ClassManager.GetClass(classId);

            if (@class is null)
            {
                return Chip("-", "tag");
            }

            var picture = @class.Icon?.Uri?.ToString();
            var chip = Chip(@class.Name, "tag", string.IsNullOrWhiteSpace(picture)
                ? Icon(new IconClass())
                : new HtmlElementMultimediaImg() { Src = picture, Alt = string.Empty, Width = 16, Height = 16 });
            var uri = CoreHub.GetUri<global::KleeneStar.Core.WWW.Class._classid_.Index>()?.BindParameters(new ClassIdParameter(@class.Id))?.ToString();

            return uri is null ? chip : HtmlNodes.Link("wx-link", uri, chip);
        }

        /// <summary>
        /// Returns a workflow state as a chip, or a muted text without one.
        /// </summary>
        /// <param name="statusId">The state, or <see langword="null"/>.</param>
        /// <param name="none">The i18n key of the text without a state.</param>
        /// <param name="request">The request, for the reader's language.</param>
        /// <returns>The node.</returns>
        public static IHtmlNode Status(Guid? statusId, string none, IRequest request)
        {
            return StatusName(statusId) is { } name
                ? Chip(name, "tag", Icon(new IconCircleDot()))
                : Muted(I18N.Translate(request, none));
        }

        /// <summary>
        /// Returns the name of a workflow state.
        /// </summary>
        /// <param name="statusId">The state, or <see langword="null"/>.</param>
        /// <returns>The name, or <see langword="null"/>.</returns>
        public static string StatusName(Guid? statusId)
        {
            return statusId is Guid id ? CoreHub.StatusManager.GetStatus(id)?.Name : null;
        }

        /// <summary>
        /// Returns a text that says less than its surroundings.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <returns>The node.</returns>
        public static IHtmlNode Muted(string text)
        {
            return HtmlNodes.Span("text-muted", HtmlNodes.Text(text));
        }

        /// <summary>
        /// Returns a moment in the reader's format.
        /// </summary>
        /// <param name="moment">The moment (UTC).</param>
        /// <param name="request">The request, for the reader's culture.</param>
        /// <returns>The node.</returns>
        public static IHtmlNode Moment(DateTime moment, IRequest request)
        {
            return Line(Icon(new IconClock()), new HtmlElementTextSemanticsTime(HtmlNodes.Text(MomentText(moment, request)))
                .With("datetime", DateTime.SpecifyKind(moment, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// Returns a moment as text in the reader's format.
        /// </summary>
        /// <param name="moment">The moment (UTC).</param>
        /// <param name="request">The request, for the reader's culture.</param>
        /// <returns>The text.</returns>
        public static string MomentText(DateTime moment, IRequest request)
        {
            return DateTime.SpecifyKind(moment, DateTimeKind.Utc).ToLocalTime().ToString("g", request?.Culture ?? CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Returns an account with its avatar.
        /// </summary>
        /// <param name="id">The id of the row.</param>
        /// <param name="identityId">The account; empty for a rule or the workflow.</param>
        /// <returns>The row.</returns>
        public static ObjectPersonRow Person(string id, Guid identityId)
        {
            var identity = identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId);

            return new ObjectPersonRow(id)
            {
                Name = identity is null
                    ? "kleenestar.core:approval.person.none"
                    : string.IsNullOrWhiteSpace(identity.Name) ? identity.UserName : identity.Name,
                Image = ObjectBoardProjection.AvatarImage(identity),
                Muted = identity is null
            };
        }

        /// <summary>
        /// Returns how a step is decided.
        /// </summary>
        /// <param name="mode">The mode.</param>
        /// <param name="quorum">The number of approvals a quorum needs.</param>
        /// <param name="request">The request, for the reader's language.</param>
        /// <returns>The text.</returns>
        public static string Mode(ApprovalMode mode, int quorum, IRequest request)
        {
            return mode == ApprovalMode.Quorum
                ? string.Format(I18N.Translate(request, "kleenestar.core:approval.mode.quorum.n"), quorum)
                : I18N.Translate(request, $"kleenestar.core:approval.mode.{mode.ToString().ToLowerInvariant()}");
        }

        /// <summary>
        /// Returns why the object did not move after the decision, in the reader's language.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <param name="request">The request, for the reader's language.</param>
        /// <returns>The text, or <see langword="null"/> when it moved.</returns>
        public static string Outcome(Approval approval, IRequest request)
        {
            return ApprovalProblemText.Translate(approval.Outcome, key => I18N.Translate(request, key));
        }

        /// <summary>
        /// Returns the note of an approval; what the manager noted when it requested the approval
        /// again is told in the reader's language.
        /// </summary>
        /// <param name="approval">The approval.</param>
        /// <param name="request">The request, for the reader's language.</param>
        /// <returns>The text, or <see langword="null"/>.</returns>
        public static string Note(Approval approval, IRequest request)
        {
            return ApprovalProblemText.Translate(approval.Note, key => I18N.Translate(request, key));
        }

        /// <summary>
        /// Returns the approvers of a step by name; one that is gone keeps what the policy said.
        /// </summary>
        /// <param name="step">The step.</param>
        /// <returns>The names, separated by commas.</returns>
        public static string Approvers(ApprovalStep step)
        {
            var groups = step.Groups.Select(x => CoreHub.GroupManager.GetGroup(x)?.Name);
            var people = step.Identities.Select(x => CoreHub.IdentityManager.GetIdentity(x)).Select(x => string.IsNullOrWhiteSpace(x?.Name) ? x?.UserName : x.Name);
            var names = groups.Concat(people).ToList();

            return names.Count == 0 || names.Any(string.IsNullOrWhiteSpace) ? step.Approvers : string.Join(", ", names);
        }

        /// <summary>
        /// Returns the heading of a section of a page.
        /// </summary>
        /// <param name="key">The i18n key.</param>
        /// <returns>The control.</returns>
        public static ControlText Heading(string key)
        {
            return new ControlText()
            {
                Text = _ => key,
                Format = _ => TypeFormatText.H5,
                Margin = _ => new PropertySpacingMargin(PropertySpacing.Space.None, PropertySpacing.Space.None, PropertySpacing.Space.Four, PropertySpacing.Space.Two)
            };
        }

        /// <summary>
        /// Returns the card of a step: its marker and name, what is said about it, its content.
        /// </summary>
        /// <param name="marker">The number or icon.</param>
        /// <param name="name">The name.</param>
        /// <param name="chips">What is said beside the name.</param>
        /// <param name="content">The content.</param>
        /// <param name="border">The colour of the border, or <see langword="null"/>.</param>
        /// <returns>The card.</returns>
        public static HtmlElement Card(IHtmlNode marker, string name, IEnumerable<IHtmlNode> chips, IEnumerable<IHtmlNode> content, string border = null)
        {
            var head = Line([marker, HtmlNodes.Span("fw-semibold", HtmlNodes.Text(name)), .. chips]);

            return new HtmlElementTextContentLi([head, .. content.Where(x => x is not null)])
            {
                Class = Css.Concatenate("border rounded p-3 mb-2", border is null ? null : $"border-{border}")
            };
        }
    }

    /// <summary>
    /// The steps of a policy in the order they are passed, each with its approvers.
    /// </summary>
    /// <param name="id">The id of the control.</param>
    /// <param name="script">The steps of the policy.</param>
    /// <param name="classId">The class of the policy, whose fields the steps may name.</param>
    internal sealed class ApprovalStepsControl(string id, string script, Guid classId) : Control(id)
    {
        /// <summary>
        /// Renders the steps.
        /// </summary>
        /// <param name="renderContext">The context for rendering the control.</param>
        /// <param name="visualTree">The visual tree of the page.</param>
        /// <returns>The list.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var request = renderContext.Request;
            var list = new HtmlElementTextContentOl() { Id = Id, Class = "list-unstyled mb-0" };
            var number = 0;

            string Translate(string key) => I18N.Translate(request, key);

            foreach (var step in ApprovalSteps.Parse(script))
            {
                number++;

                var chips = new List<IHtmlNode> { ApprovalSheet.Chip(ApprovalSheet.Mode(step.Mode, step.Quorum, request), "primary") };

                if (step.DueHours is int hours)
                {
                    chips.Add(ApprovalSheet.Chip(string.Format(Translate("kleenestar.core:approval.step.within"), hours), "tag", ApprovalSheet.Icon(new IconClock())));
                }

                var people = HtmlNodes.Div("d-flex flex-wrap gap-3 mt-2", step.Approvers.Select((text, index) => Who(text, $"{Id}-{number}-{index}")));
                var reviewers = step.Reviewers.Count == 0
                    ? null
                    : HtmlNodes.Div("mt-2", ApprovalSheet.Line([ApprovalSheet.Muted(Translate("kleenestar.core:approval.step.reviewers")), .. step.Reviewers.Select((text, index) => Who(text, $"{Id}-{number}-r{index}"))]));
                var condition = step.Condition is null
                    ? null
                    : HtmlNodes.Div("mt-2", ApprovalSheet.Line(ApprovalSheet.Muted(Translate("kleenestar.core:approval.step.condition")), new HtmlElementTextSemanticsCode(new HtmlText(step.Condition))));

                list.Add(ApprovalSheet.Card(HtmlNodes.Span("badge rounded-pill text-bg-secondary", HtmlNodes.Text(number.ToString(CultureInfo.InvariantCulture))), step.Name, chips, [people, reviewers, condition]));
            }

            return list;

            IHtmlNode Who(string text, string id) => ApprovalSteps.ResolveApprover(text) switch
            {
                Group group => new ObjectPersonRow(id) { Name = group.Name, Group = true }.Render(renderContext, visualTree),
                Identity identity => ApprovalSheet.Person(id, identity.Id).Render(renderContext, visualTree),
                IApproverSource source => ApprovalSheet.Chip(Determined(source, ApproverReference.Parse(text)), "primary", ApprovalSheet.Icon(source.Icon ?? new IconSitemap())),
                _ => ApprovalSheet.Chip(string.Format(Translate("kleenestar.core:approval.step.unknown"), text), "danger")
            };

            string Determined(IApproverSource source, ApproverReference reference)
            {
                var name = string.IsNullOrEmpty(reference.Argument) ? Translate(source.Label) : reference.Argument;

                if (string.IsNullOrEmpty(reference.Field))
                {
                    return name;
                }

                var field = ApprovalSteps.FieldsOf($"x: any {reference}", classId).FirstOrDefault();

                return string.Format(Translate("kleenestar.core:approval.step.source.field"), name, field?.DisplayName ?? field?.Name ?? reference.Field);
            }
        }
    }

    /// <summary>
    /// The course of an approval: every step with its state, who decided what and why, and whom
    /// the current one awaits.
    /// </summary>
    /// <param name="id">The id of the control.</param>
    /// <param name="approval">The approval with its decisions.</param>
    internal sealed class ApprovalProgressControl(string id, Approval approval) : Control(id)
    {
        /// <summary>
        /// Renders the course.
        /// </summary>
        /// <param name="renderContext">The context for rendering the control.</param>
        /// <param name="visualTree">The visual tree of the page.</param>
        /// <returns>The list.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var request = renderContext.Request;
            var list = new HtmlElementTextContentOl() { Id = Id, Class = "list-unstyled mb-0" };
            var steps = ApprovalSteps.Of(approval);

            string Translate(string key) => I18N.Translate(request, key);

            for (var index = 0; index < steps.Count; index++)
            {
                var step = steps[index];
                var decisions = approval.Decisions.Where(x => x.Step == index).OrderBy(x => x.Decided).ToList();
                var current = approval.State == ApprovalState.Pending && index == approval.CurrentStep;
                var (state, tone, icon) = StateOf(step, index, decisions);
                var chips = new List<IHtmlNode>
                {
                    ApprovalSheet.Chip(Translate($"kleenestar.core:approval.step.state.{state}"), tone),
                    ApprovalSheet.Muted(ApprovalSheet.Mode(step.Mode, step.Quorum, request))
                };

                if (current && ApprovalView.DueOf(approval) is DateTime due)
                {
                    var overdue = due <= DateTime.UtcNow;

                    chips.Add(ApprovalSheet.Chip
                    (
                        string.Format(Translate(overdue ? "kleenestar.core:approval.step.overdue" : "kleenestar.core:approval.step.due"), ApprovalSheet.MomentText(due, request)),
                        overdue ? "danger" : "tag",
                        ApprovalSheet.Icon(overdue ? new IconTriangleExclamation() : new IconClock())
                    ));
                }

                var content = new List<IHtmlNode>();

                // why the step is not with the one it was meant for
                if (step.Applies && step.Review)
                {
                    content.Add(HtmlNodes.Div("mt-2", ApprovalSheet.Line
                    ([
                        ApprovalSheet.Chip(Translate("kleenestar.core:approval.step.review"), "warning", ApprovalSheet.Icon(new IconTriangleExclamation())),
                        .. step.ReviewReasons.Distinct().Select(x => ApprovalSheet.Muted(Translate(x)))
                    ])));
                }

                foreach (var decision in decisions)
                {
                    var approved = decision.Verdict == ApprovalVerdict.Approve;
                    var row = ApprovalSheet.Person($"{Id}-{index}-{decision.IdentityId:N}", decision.IdentityId);

                    row.Caption = ApprovalSheet.MomentText(decision.Decided, request);
                    row.Status = approved ? "kleenestar.core:object.property.people.approved" : "kleenestar.core:object.property.people.rejected";
                    row.StatusTone = approved ? "success" : "danger";
                    content.Add(HtmlNodes.Div("mt-2", row.Render(renderContext, visualTree)));

                    if (decision.Reason is not null)
                    {
                        content.Add(HtmlNodes.Div("border-start ps-3 ms-3 mt-1 ks-field-multiline", HtmlNodes.Text(decision.Reason)));
                    }
                }

                // whom the step awaits, or would have
                if (step.Applies && decisions.Count == 0 || current)
                {
                    content.Add(HtmlNodes.Div("mt-2 small", ApprovalSheet.Muted(string.Format(Translate("kleenestar.core:approval.step.approvers"), ApprovalSheet.Approvers(step)))));
                }

                list.Add(ApprovalSheet.Card(ApprovalSheet.Icon(icon), step.Name, chips, content, current ? "warning" : null));
            }

            return list;
        }

        /// <summary>
        /// Returns the state of a step, its tone and its icon.
        /// </summary>
        /// <param name="step">The step.</param>
        /// <param name="index">Its place among the steps, counted from zero.</param>
        /// <param name="decisions">The decisions on the step.</param>
        /// <returns>The i18n key or text of the state, its tone and its icon.</returns>
        private (string State, string Tone, IIcon Icon) StateOf(ApprovalStep step, int index, List<ApprovalDecision> decisions)
        {
            if (!step.Applies)
            {
                return ("skipped", "secondary", new IconForward());
            }

            if (decisions.Any(x => x.Verdict == ApprovalVerdict.Reject))
            {
                return ("rejected", "danger", new IconCircleXmark());
            }

            if (index < approval.CurrentStep || approval.State == ApprovalState.Approved)
            {
                return ("approved", "success", new IconCircleCheck());
            }

            return approval.State == ApprovalState.Pending && index == approval.CurrentStep
                ? ("current", "warning", new IconHourglassHalf())
                : (approval.State == ApprovalState.Pending ? "waiting" : "undecided", "secondary", new IconCircle());
        }
    }
}
