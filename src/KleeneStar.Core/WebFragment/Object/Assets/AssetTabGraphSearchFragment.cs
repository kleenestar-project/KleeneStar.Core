using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebFragment;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// Search header of the asset graph tab: an advanced-search control whose prompt
    /// history and lookahead come from the asset Wql endpoint, while the entered query is
    /// written into the shared query state of <see cref="AssetTabGraphFragment"/>.
    /// </summary>
    /// <remarks>
    /// It leads the tab (order 0), above the quickfilter and the graph, and drives the graph
    /// through the <see cref="AssetGraphResource"/> binding rather than through a bind wire
    /// — the graph viewer has none.
    /// </remarks>
    [Section<SectionTabTemplatePrimary>]
    [Scope<AssetTabGraphTemplateFragment>]
    [Order(0)]
    [Cache]
    public sealed class AssetTabGraphSearchFragment : FragmentControlPanel
    {
        /// <summary>
        /// Represents the unique identifier for the content used in the application.
        /// </summary>
        public static readonly string ContentId = "id_5C1B9E07D2A84F36A4E8B1C92D7F0A63";

        /// <summary>
        /// Gets the search control used to query the graph.
        /// </summary>
        public ControlAdvancedSearch Search { get; } = new ControlAdvancedSearch(ContentId)
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Wql>().ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public AssetTabGraphSearchFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            // the cast picks the writing-surface overload of Resource<T> — without it the
            // compiler settles on the ControlDataList one and fails on the receiver type
            ((IViewStateModelBound)Search).Resource<AssetGraphResource>().Model("search");

            Add(Search);
        }
    }
}
