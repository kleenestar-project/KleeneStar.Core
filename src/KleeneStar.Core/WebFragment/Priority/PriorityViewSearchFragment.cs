using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.Priority
{
    /// <summary>
    /// Represents the header of the priority view: the advanced search and, on the same row to
    /// the right of it, the quick filters.
    /// </summary>
    /// <remarks>
    /// The two share one header rather than standing in two sections one below the other, so
    /// the tab spends a single row on them (kleenestar.css, <c>ks-searchbar</c>).
    /// </remarks>
    [Section<SectionViewHeaderPrimary>]
    //[Policy<PriorityViewPolicy>]
    [Scope<PriorityViewFragment>]
    [Cache]
    public sealed class PriorityViewSearchFragment : FragmentControlViewHeader
    {
        /// <summary>
        /// Represents the unique identifier for the content used in the application.
        /// </summary>
        public static readonly string ContentId = "id_8195591FA8D74A219F42BCF72BA6453C";

        /// <summary>
        /// Gets the search control used to query and filter data.
        /// </summary>
        public ControlAdvancedSearch Search { get; } = new ControlAdvancedSearch(ContentId)
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Priorities.Wql>().ToString())
        };

        /// <summary>
        /// Represents the unique identifier of the quick filter control, which is also the
        /// scope the views follow it by.
        /// </summary>
        public static readonly string QuickfilterId = "id_65EEEE05CCBF4B99823A466228A47221";

        /// <summary>
        /// Gets the quick filter control for REST-based workspace queries.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new ControlDataQuickbar(QuickfilterId)
        {
            Scope = _ => QuickfilterId,
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Priorities._classid_.Quickfilter>().ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public PriorityViewSearchFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(new ControlPanel(null, Search, Quickfilter)
            {
                Classes = ["ks-searchbar"]
            });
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
