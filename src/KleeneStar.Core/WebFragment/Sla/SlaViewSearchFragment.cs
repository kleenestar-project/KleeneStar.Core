using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.Sla
{
    /// <summary>
    /// Advanced-search input and quickfilter bar of the SLA-policy view, side by side like on
    /// the other class structure pages; the search is backed by the SLA WQL endpoint.
    /// </summary>
    [Section<SectionViewHeaderPrimary>]
    [Scope<SlaViewFragment>]
    [Cache]
    public sealed class SlaViewSearchFragment : FragmentControlViewHeader
    {
        /// <summary>
        /// Stable HTML content id used by the table to bind the search expression.
        /// </summary>
        public static readonly string ContentId = "id_3FAA1F60D9F1480A8E72FF7C9DC9E6DA";

        /// <summary>
        /// Gets the advanced-search control.
        /// </summary>
        public ControlAdvancedSearch Search { get; } = new(ContentId)
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Slas.Wql>().ToString())};

        /// <summary>
        /// Stable HTML content id and scope of the quickfilter bar the table follows.
        /// </summary>
        public static readonly string QuickfilterId = "id_E8732FCDFBA94A1D9F71B91F86B7F03A";

        /// <summary>
        /// Gets the quickfilter bar.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new(QuickfilterId)
        {
            Scope = _ => QuickfilterId,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Slas._classid_.Quickfilter>().ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The fragment context.</param>
        public SlaViewSearchFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(new ControlPanel(null, Search, Quickfilter)
            {
                Classes = ["ks-searchbar"]
            });
        }

        /// <summary>
        /// Renders the fragment.
        /// </summary>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree);
        }
    }
}
