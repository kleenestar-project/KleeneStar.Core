using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebParameter;
using System;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Imports
{
    /// <summary>
    /// The imports of the workspace in the sidebar.
    /// </summary>
    [Section<SectionSidebarPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Imports._workspacekey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Index>]
    [Cache]
    public sealed class ImportSidebarDefinitionsFragment : FragmentControlSidebarItemLink
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ImportSidebarDefinitionsFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the imports.
        /// </summary>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var request = renderContext?.Request;

            if (ImportView.Workspace(request) is not { } workspace || !FragmentContext.Check(request))
            {
                return null;
            }

            var definitions = CoreHub.ImportManager.GetImports(workspace.Id);

            if (definitions.Count == 0)
            {
                return null;
            }

            var key = new WorkspaceKeyParameter(workspace.Key);
            var currentId = Guid.TryParse(request.GetParameter<ImportIdParameter>()?.Value, out var id) ? id : Guid.Empty;
            var nodes = new HtmlList();

            nodes.Add(new ControlSidebarItemHeader("import-sidebar-header")
            {
                Text = _ => "kleenestar.core:import.manage.title"
            }.Render(renderContext, visualTree));

            foreach (var definition in definitions)
            {
                var uri = ImportPages.Uri<global::KleeneStar.Core.WWW.Imports._workspacekey_.Definitions._importid_.Index>(key, definition.Id);
                var name = definition.Name;
                var enabled = definition.Enabled;
                var current = definition.Id == currentId;

                nodes.Add(new ControlSidebarItemLink($"import-sidebar-{definition.Id}")
                {
                    Text = _ => name,
                    Tooltip = _ => name,
                    Icon = _ => enabled ? new IconDownload() : new IconCirclePause(),
                    Mode = _ => TypeSidebarMode.Icon,
                    Uri = _ => uri,
                    Active = _ => current ? TypeActive.Active : TypeActive.None
                }.Render(renderContext, visualTree));
            }

            return nodes;
        }
    }
}
