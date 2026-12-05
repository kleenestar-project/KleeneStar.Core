using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using QuickfilterApi = KleeneStar.Core.WWW.Api._1_.Objects._workspacekey_.KanbanQuickfilter;

namespace KleeneStar.Core.WebFragment.Object.Issues
{
    /// <summary>
    /// Provides the editable issue dashboard and its object query controls.
    /// </summary>
    [Section<SectionTabTemplatePrimary>]
    [Scope<IssueTabDashboardTemplateFragment>]
    [Order(0)]
    [Cache]
    public sealed class IssueTabDashboardFragment : DashboardFragmentBase
    {
        /// <summary>
        /// Initializes the dashboard for the workspace's issue objects.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public IssueTabDashboardFragment(IFragmentContext fragmentContext)
            : base(fragmentContext, new ControlAdvancedSearch("id_issue_dashboard_search")
            {
                ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Issues._workspacekey_.Wql>().ToString())
            }, WorkspaceQuickbar<QuickfilterApi>("id_issue_dashboard_quickbar", QuickfilterApi.ViewKey))
        {
            ServiceFactory = _ => DataServiceDescriptor.Data(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Objects._workspacekey_.Dashboard>().ToString());
        }
    }
}
