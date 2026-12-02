using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// Quickfilter header of the asset overview: offers the personal scope chips
    /// (starred, assigned to me, created by me, archived) served by the asset
    /// quickfilter endpoint.
    /// </summary>
    [Section<SectionViewHeaderSecondary>]
    [Scope<AssetTabViewFragment>]
    [Cache]
    public sealed class AssetTabViewQuickfilterFragment : FragmentControlViewHeader
    {
        /// <summary>
        /// Represents the unique identifier for the content.
        /// </summary>
        public static readonly string ContentId = "id_A5B6ED48E05A4B27860F4A75DF5FF06D";

        /// <summary>
        /// Gets the quick filter control for the REST-based asset queries.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new ControlDataQuickbar(ContentId)
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Quickfilter>().ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public AssetTabViewQuickfilterFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Quickfilter.Add(global::KleeneStar.Core.WebHierarchy.HierarchyPathChip.Build<global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Table>
            (
                global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.KanbanQuickfilter.ViewKey,
                renderContext => renderContext.Request?.GetParameter<global::KleeneStar.Core.WebParameter.WorkspaceKeyParameter>()?.Value
            ));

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
