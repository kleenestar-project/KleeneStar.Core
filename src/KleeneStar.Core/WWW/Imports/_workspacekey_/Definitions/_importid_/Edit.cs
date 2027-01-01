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
    /// Changes an import with the wizard, in a modal.
    /// </summary>
    [WebIcon<IconPen>]
    [Title("kleenestar.core:import.edit")]
    [Scope<IScopeGeneral>]
    [Scope<IScopeWorkspaceAdministration>]
    public sealed class Edit : IPage<VisualTreeWebApp>, IScopeGeneral, IScopeWorkspaceAdministration
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Edit()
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
            var definition = ImportPages.Definition(renderContext, workspace);

            visualTree.Content.MainPanel.Headline.Title = "kleenestar.core:import.edit";

            if (definition is not null)
            {
                visualTree.Content.MainPanel.AddPrimary(ImportWizard.Build(workspace, definition, renderContext));
            }
        }
    }
}
