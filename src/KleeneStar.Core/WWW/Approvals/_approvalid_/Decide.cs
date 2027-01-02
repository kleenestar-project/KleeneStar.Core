using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Approvals._approvalid_
{
    /// <summary>
    /// The decision of an approver: what is to be approved, the step it is about, and the verdict
    /// with its reason.
    /// </summary>
    /// <remarks>
    /// An approval is reached through its object: whoever cannot read the object is told that there
    /// is no such approval.
    /// The form is shown only to an approver of the step the approval awaits; the endpoint checks
    /// the same again.
    /// </remarks>
    [WebIcon<IconStamp>]
    [Title("kleenestar.core:approval.decide.title")]
    [Scope<IScopeGeneral>]
    public sealed class Decide : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Decide()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:approval.decide.title";

            if (Index.Resolve(renderContext.Request, out var @object) is not { } approval)
            {
                Index.Missing(visualTree);

                return;
            }

            visualTree.BreadcrumbUri = ApprovalView.Trail(renderContext, @object, ApprovalView.ApprovalUri<Index>(approval.Id), renderContext.Request.Uri);

            if (!CoreHub.ApprovalManager.IsApprover(approval, CoreHub.SessionManager.GetCurrentIdentityId(renderContext.Request)))
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlText() { Text = _ => "kleenestar.core:approval.decide.notyours" });

                return;
            }

            var steps = CoreHub.ApprovalManager.StepsOf(approval);
            var heading = $"{@object.Key} · {@object.Summary}";
            var step = string.Format(I18N.Translate(renderContext, "kleenestar.core:approval.decide.step"), approval.PolicyName, approval.CurrentStep + 1, steps.Count, steps[approval.CurrentStep].Name);
            var form = new ControlDataForm("approval-decide-form")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Approvals.Decide>()?.ToString()),
                Method = _ => RequestMethod.POST,
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };

            form.Add(new ControlFormItemStaticText() { Text = _ => heading, Classes = ["fw-bold"] });
            form.Add(new ControlFormItemStaticText() { Text = _ => step });

            if (!string.IsNullOrWhiteSpace(approval.Note))
            {
                var note = ApprovalSheet.Note(approval, renderContext.Request);

                form.Add(new ControlFormItemStaticText() { Label = _ => "kleenestar.core:approval.request.note", Text = _ => note });
            }

            var verdict = new ControlFormItemInputTile("approval-verdict")
            {
                Name = _ => "verdict",
                Label = _ => "kleenestar.core:approval.decide.verdict",
                Columns = _ => 2,
                Required = _ => true
            };

            verdict.Add
            (
                new ControlTileCard("approve") { Header = _ => "kleenestar.core:approval.verdict.approve", Icon = _ => new IconCircleCheck() },
                new ControlTileCard("reject") { Header = _ => "kleenestar.core:approval.verdict.reject", Icon = _ => new IconCircleXmark() }
            );

            form.Add(new PresetHiddenInput("approval-decide-id") { Name = _ => "approval", Value = _ => approval.Id.ToString() });
            form.Add
            (
                verdict,
                new ControlFormItemInputText("approval-reason")
                {
                    Name = _ => "reason",
                    Label = _ => "kleenestar.core:approval.decide.reason",
                    Format = _ => TypeEditTextFormat.Multiline,
                    MaxLength = _ => 2048,
                    Rows = _ => 3,
                    Help = _ => "kleenestar.core:approval.decide.reason.help"
                }
            );
            form.AddPrimaryButton(new ControlFormItemButtonSubmit()
            {
                Text = _ => "kleenestar.core:approval.decide.submit",
                Icon = _ => new IconStamp(),
                Color = _ => new PropertyColorButton(TypeColorButton.Primary)
            });
            visualTree.Content.MainPanel.AddPrimary(form);
        }
    }
}
