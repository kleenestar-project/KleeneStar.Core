using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.Class
{
    /// <summary>
    /// Represents the header of the class view: the advanced search and, on the same row to
    /// the right of it, the quick filters.
    /// </summary>
    /// <remarks>
    /// The two share one header rather than standing in two sections one below the other, so
    /// the class page spends a single row on them (kleenestar.css, <c>ks-searchbar</c>), as
    /// do the tabs of a class (fields, forms, priorities, security levels, statuses,
    /// workflows). The views follow the quickbar of the document (<see cref="BindQuickbar"/>),
    /// so where it stands does not matter to them. The object overviews keep their quick
    /// filters in a row of their own.
    /// </remarks>
    [Section<SectionViewHeaderPrimary>]
    //[Policy<ClassViewPolicy>]
    [Scope<ClassViewFragment>]
    [Cache]
    public sealed class ClassViewSearchFragment : FragmentControlViewHeader
    {
        /// <summary>
        /// Represents the unique identifier for the content used in the application.
        /// </summary>
        public static readonly string ContentId = "id_2016791435AD48E3B48E75E0D2EA31EC";

        /// <summary>
        /// Represents the unique identifier of the quick filter control.
        /// </summary>
        public static readonly string QuickfilterId = "id_E6A07F1B11914ED3B8C9C3894346FB44";

        /// <summary>
        /// Gets the search control used to query and filter data.
        /// </summary>
        public ControlAdvancedSearch Search { get; } = new ControlAdvancedSearch(ContentId)
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Classes.Wql>().ToString())
        };

        /// <summary>
        /// Gets the quick filter control for REST-based workspace queries.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new ControlDataQuickbar(QuickfilterId)
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Classes._workspacekey_.Quickfilter>().ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ClassViewSearchFragment(IFragmentContext fragmentContext)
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
