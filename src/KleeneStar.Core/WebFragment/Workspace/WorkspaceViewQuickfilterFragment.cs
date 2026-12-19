using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebPage;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.Workspace
{
    /// <summary>
    /// Represents a fragment that provides a quick filter control for REST-based workspace queries in
    /// the workspace view.
    /// </summary>
    [Section<SectionViewHeaderSecondary>]
    //[Policy<WorkspaceViewPolicy>]
    [Scope<WorkspaceViewFragment>]
    [Cache]
    public sealed class WorkspaceViewQuickfilterFragment : FragmentControlViewHeader
    {
        /// <summary>
        /// Represents the unique identifier for the content.
        /// </summary>
        public static readonly string ContentId = "id_2C2AC0BB3EF34406B902704ACA303FA5";

        /// <summary>
        /// Gets the quick filter control for REST-based workspace queries.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new ControlDataQuickbar(ContentId)
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.Quickfilter>().ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public WorkspaceViewQuickfilterFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            // workspaces inherit from one another, so the list starts as the inheritance tree;
            // Flat is the plain list
            Quickfilter.Add(new ControlDataQuickhierarchyItem()
            {
                Text = _ => "kleenestar.core:hierarchypath.chip.label",
                Icon = _ => new IconSitemap(),
                RestEndpoint = _ => CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Workspaces.Table>(),
                Default = _ => global::KleeneStar.Core.WebHierarchy.HierarchyPathPresets.Inheritance
            });

            Add(Quickfilter);
        }

        /// <summary>
        /// Renders the control as an HTML node.
        /// </summary>
        /// <param name="renderContext">
        /// The context in which the control is rendered.
        /// </param>
        /// <param name="visualTree">
        /// The visual tree representing the control's structure.
        /// </param>
        /// <returns>
        /// An HTML node representing the rendered control.
        /// </returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree);
        }
    }
}
