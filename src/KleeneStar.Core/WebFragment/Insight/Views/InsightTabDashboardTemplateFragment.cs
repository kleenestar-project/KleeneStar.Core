using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;

namespace KleeneStar.Core.WebFragment.Insight.Views
{
    /// <summary>
    /// Provides the template for an independently configured dashboard tab of an insight.
    /// </summary>
    [Section<WebExpress.WebUI.WebSection.SectionTabViewPrimary>]
    [Scope<InsightTabFragment>]
    [Order(1)]
    [Cache]
    public sealed class InsightTabDashboardTemplateFragment : InsightTabTemplateFragmentBase
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public InsightTabDashboardTemplateFragment(IFragmentContext fragmentContext)
            : base(fragmentContext, InsightViewTypes.Dashboard)
        {
        }
    }

    /// <summary>
    /// Provides an insight's editable dashboard and its object query controls.
    /// </summary>
    [Section<SectionTabTemplatePrimary>]
    [Scope<InsightTabDashboardTemplateFragment>]
    [Order(0)]
    [Cache]
    public sealed class InsightTabDashboardFragment : DashboardFragmentBase
    {
        /// <summary>
        /// Initializes the dashboard for the objects of the insight.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public InsightTabDashboardFragment(IFragmentContext fragmentContext)
            : base(fragmentContext, InsightViewControls.BuildSearch("id_insight_dashboard_search"),
                InsightViewControls.BuildQuickfilter<global::KleeneStar.Core.WWW.Api._1_.Insights._insightid_.BoardQuickfilter>("id_insight_dashboard_quickbar"))
        {
            ServiceFactory = _ => DataServiceDescriptor.Data(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Insights._insightid_.View>().ToString());
        }
    }
}
