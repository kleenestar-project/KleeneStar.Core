using KleeneStar.Core.WebApproval;
using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Core.WebScope;
using KleeneStar.Model.Entities;
using System.Globalization;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebPage;
using WebExpress.WebApp.WebScope;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebPage;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_
{
    /// <summary>
    /// Confirms a run of an import now.
    /// </summary>
    [WebIcon<IconPlay>]
    [Title("kleenestar.core:import.run.now")]
    [Scope<IScopeGeneral>]
    [Scope<IScopeWorkspaceAdministration>]
    public sealed class Run : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeWorkspaceAdministration
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Run()
        {
        }

        /// <summary>
        /// Processing of the resource.
        /// </summary>
        /// <param name="renderContext">The context for rendering the page.</param>
        /// <param name="visualTree">The visual tree of the web application.</param>
        public void Process(IRenderContext renderContext, VisualTreeWebApp visualTree)
        {
            var workspace = ImportPages.Open(renderContext, visualTree, renderContext.Request.Uri);
            var keyParameter = renderContext.Request.GetParameter<WorkspaceKeyParameter>();
            var definition = ImportPages.Definition(renderContext, workspace);

            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:import.run.now";

            if (definition is null)
            {
                return;
            }

            var name = definition.Name;

            // a dialog takes over the form alone, so what the reader is told belongs into it
            var form = new ControlDataForm("import-run-form")
            {
                ServiceFactory = _ => DataServiceDescriptor.FormData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Imports._workspacekey_.Run>()?.BindParameters(keyParameter)?.ToString()),
                Method = _ => RequestMethod.POST,
                SuccessAction = _ => TypeRestFormSuccess.FollowUri
            };

            form.Add(new ControlFormItemStaticText() { Text = _ => name, Classes = ["fw-bold"] });
            form.Add(new ControlFormItemStaticText() { Text = _ => "kleenestar.core:import.run.help" });
            form.Add(new PresetHiddenInput("import-run-id") { Name = _ => "id", Value = _ => definition.Id.ToString() });
            form.AddPrimaryButton(new ControlFormItemButtonSubmit()
            {
                Text = _ => "kleenestar.core:import.run.now",
                Icon = _ => new IconPlay(),
                Color = _ => new PropertyColorButton(TypeColorButton.Success)
            });
            visualTree.Content.MainPanel.AddPrimary(form);
        }
    }
}
