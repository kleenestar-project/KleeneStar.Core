using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Approvals._approvalid_
{
    /// <summary>
    /// Confirms withdrawing a pending approval.
    /// </summary>
    /// <remarks>
    /// An approval is reached through its object: whoever cannot read the object is told that there
    /// is no such approval.
    /// </remarks>
    [WebIcon<IconBan>]
    [Title("kleenestar.core:approval.cancel.title")]
    [Scope<IScopeGeneral>]
    public sealed class Cancel : IPage<VisualTreeWebApp>, IScopeGeneral
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Cancel()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:approval.cancel.title";

            if (Index.Resolve(renderContext.Request, out var @object) is not { } approval)
            {
                Index.Missing(visualTree);

                return;
            }

            visualTree.BreadcrumbUri = ApprovalView.Trail(renderContext, @object, ApprovalView.ApprovalUri<Index>(approval.Id), renderContext.Request.Uri);

            if (!ApprovalView.MayCancel(approval, @object, renderContext.Request))
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlText() { Text = _ => "kleenestar.core:approval.cancel.notyours" });

                return;
            }

            var heading = $"{@object.Key} · {approval.PolicyName}";
            var form = new ControlDataForm("approval-cancel-form")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Approvals.Cancel>()?.ToString()),
                Method = _ => RequestMethod.POST,
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };

            form.Add(new ControlFormItemStaticText() { Text = _ => heading, Classes = ["fw-bold"] });
            form.Add(new ControlFormItemStaticText() { Text = _ => "kleenestar.core:approval.cancel.description" });
            form.Add(new PresetHiddenInput("approval-cancel-id") { Name = _ => "approval", Value = _ => approval.Id.ToString() });
            form.AddPrimaryButton(new ControlFormItemButtonSubmit()
            {
                Text = _ => "kleenestar.core:approval.cancel.submit",
                Icon = _ => new IconBan(),
                Color = _ => new PropertyColorButton(TypeColorButton.Danger)
            });
            visualTree.Content.MainPanel.AddPrimary(form);
        }
    }
}
