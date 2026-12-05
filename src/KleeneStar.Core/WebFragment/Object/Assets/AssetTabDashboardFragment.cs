using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using QuickfilterApi = KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.KanbanQuickfilter;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// Provides the editable asset dashboard and its object query controls.
    /// </summary>
    [Section<SectionTabTemplatePrimary>]
    [Scope<AssetTabDashboardTemplateFragment>]
    [Order(0)]
    [Cache]
    public sealed class AssetTabDashboardFragment : DashboardFragmentBase
    {
        /// <summary>
        /// Initializes the dashboard for the workspace's asset objects.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public AssetTabDashboardFragment(IFragmentContext fragmentContext)
            : base(fragmentContext, new ControlAdvancedSearch("id_asset_dashboard_search")
            {
                ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Wql>().ToString())
            }, WorkspaceQuickbar<QuickfilterApi>("id_asset_dashboard_quickbar", QuickfilterApi.ViewKey))
        {
            ServiceFactory = _ => DataServiceDescriptor.Data(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Dashboard>().ToString());
        }
    }
}
