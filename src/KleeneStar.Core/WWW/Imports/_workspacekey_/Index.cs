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

namespace KleeneStar.Core.WWW.Imports._workspacekey_
{
    /// <summary>
    /// The imports of a workspace: search, filters in the sidebar, table or list with the import
    /// beside it, pager (<see cref="ImportView"/>).
    /// </summary>
    [WebIcon<IconDownload>]
    [Title("kleenestar.core:import.manage.title")]
    [Description("kleenestar.core:import.manage.description")]
    [WorkspaceKeySegment]
    [Scope<IScopeGeneral>]
    [Scope<IScopeWorkspaceAdministration>]
    public sealed class Index : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeWorkspaceAdministration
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
            var workspace = ImportPages.Open(renderContext, visualTree);
            var keyParameter = renderContext.Request.GetParameter<WorkspaceKeyParameter>();

            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:import.manage.title";

            if (workspace is null)
            {
                return;
            }

            var addUri = CoreHub.GetUri<Add>()?.BindParameters(keyParameter);

            visualTree.Content.MainPanel.Headline.AddPrimary(new ControlButtonLink("import-add")
            {
                Text = _ => "kleenestar.core:import.add",
                Icon = _ => new IconPlus(),
                PrimaryAction = _ => new ActionModal("modal-form", addUri, TypeModalSize.ExtraLarge),
                BackgroundColor = _ => new PropertyColorButton(TypeColorButton.Primary)
            });

            if (CoreHub.ImportManager.GetImports(workspace.Id).Count == 0)
            {
                visualTree.Content.MainPanel.AddPrimary(new ControlEmptyState("import-empty")
                {
                    Icon = _ => new IconDownload(),
                    Title = _ => "kleenestar.core:import.empty",
                    Message = _ => "kleenestar.core:import.manage.description"
                });

                return;
            }

            visualTree.Content.MainPanel.AddPrimary(ImportView.View());
        }
    }
}
