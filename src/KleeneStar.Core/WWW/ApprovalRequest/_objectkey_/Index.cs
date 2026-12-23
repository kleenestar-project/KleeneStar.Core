using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.ApprovalRequest._objectkey_
{
    /// <summary>
    /// Requests an approval of an object: the policy, chosen among those of its class, and a note
    /// to the approvers. The object page opens it in a modal.
    /// </summary>
    /// <remarks>
    /// Requesting changes the object, so the page asks for the right to change it, as the endpoint does.
    /// </remarks>
    [WebIcon<IconPaperPlane>]
    [Title("kleenestar.core:approval.request.title")]
    [ObjectKeySegment]
    [Scope<IScopeGeneral>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral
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
            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:approval.request.title";

            var @object = CoreHub.ObjectManager.GetObjectByKey(renderContext.Request.GetParameter<ObjectKeyParameter>()?.Value ?? string.Empty);

            if (@object is not null)
            {
                visualTree.BreadcrumbUri = ApprovalView.Trail(renderContext, @object, renderContext.Request.Uri);
            }

            var policies = @object is not null && ContentAuthorization.MayWrite(@object, renderContext.Request)
                ? ApprovalView.Requestable(@object)
                : [];

            if (policies.Count == 0)
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlText() { Text = _ => "kleenestar.core:approval.request.none" });

                return;
            }

            var heading = $"{@object.Key} · {@object.Summary}";
            var form = new ControlDataForm("approval-request-form")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Approvals.Index>()?.ToString()),
                Method = _ => RequestMethod.POST,
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };

            // the only policy is chosen already
            var policy = new PresetInputSelection("approval-request-policy", policies.Count == 1 ? policies[0].Id.ToString() : null)
            {
                Name = _ => "policy",
                Label = _ => "kleenestar.core:approval.policy.title",
                Placeholder = _ => "kleenestar.core:approval.request.policy.placeholder",
                Required = _ => true,
                StickySelection = _ => true
            };

            foreach (var item in policies)
            {
                // the steps tell policies apart, and the search finds them too
                var text = $"{item.Name} · {string.Join(" → ", ApprovalSteps.Parse(item.Steps).Select(x => x.Name))}";

                policy.Add(new ControlFormItemInputSelectionItem(item.Id.ToString()) { Text = _ => text, Icon = _ => new IconStamp() });
            }

            form.Add(new ControlFormItemStaticText() { Text = _ => heading, Classes = ["fw-bold"] });
            form.Add(new PresetHiddenInput("approval-request-object") { Name = _ => "object", Value = _ => @object.Key });
            form.Add
            (
                policy,
                new ControlFormItemInputText("approval-request-note")
                {
                    Name = _ => "reason",
                    Label = _ => "kleenestar.core:approval.request.note",
                    Format = _ => TypeEditTextFormat.Multiline,
                    MaxLength = _ => 2048,
                    Rows = _ => 3
                }
            );
            form.AddPrimaryButton(new ControlFormItemButtonSubmit()
            {
                Text = _ => "kleenestar.core:approval.request.submit",
                Icon = _ => new IconPaperPlane(),
                Color = _ => new PropertyColorButton(TypeColorButton.Primary)
            });
            visualTree.Content.MainPanel.AddPrimary(form);
        }
    }
}
