using KleeneStar.Core.WebDataImport;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Imports
{
    /// <summary>
    /// The filters of the overview of the imports.
    /// </summary>
    [Section<SectionSidebarPreferences>]
    [Scope<global::KleeneStar.Core.WWW.Imports._workspacekey_.Index>]
    [Order(100)]
    [Cache]
    public sealed class ImportSidebarFilterFragment : FragmentControlSidebarItemLink
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ImportSidebarFilterFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Renders the filters.
        /// </summary>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            var request = renderContext?.Request;

            // without an import the overview has no table to filter
            if (ImportView.Workspace(request) is not { } workspace || !FragmentContext.Check(request) || CoreHub.ImportManager.GetImports(workspace.Id).Count == 0)
            {
                return null;
            }

            var nodes = new HtmlList();

            nodes.Add(new ControlSidebarItemLink("imports-all")
            {
                Text = _ => "kleenestar.core:import.filter.all",
                PrimaryAction = _ => new ActionFilterReset() { Exclusive = true, Group = "imports" }
            }.Render(renderContext, visualTree));

            foreach (var (id, label, icon, color) in ImportView.Filters)
            {
                nodes.Add(new ControlSidebarItemLink(id)
                {
                    Text = _ => label,
                    Tooltip = _ => label,
                    Icon = _ => icon,
                    Color = _ => new PropertyColorText(color),
                    PrimaryAction = _ => new ActionFilter() { Exclusive = true, Group = "imports" }
                }.Render(renderContext, visualTree));
            }

            return nodes;
        }
    }
}
