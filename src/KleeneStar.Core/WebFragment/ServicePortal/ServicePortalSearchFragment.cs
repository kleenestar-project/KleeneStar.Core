using KleeneStar.Core;
using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPortal;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.ServicePortal
{
    /// <summary>
    /// The search and the quickfilters of the portals.
    /// </summary>
    [Section<SectionViewHeaderPrimary>]
    [Scope<ServicePortalViewFragment>]
    [Cache]
    public sealed class ServicePortalSearchFragment : FragmentControlViewHeader
    {
        /// <summary>The identifier of the search.</summary>
        public const string SearchId = "portal-portals-search";

        /// <summary>
        /// Gets the search.
        /// </summary>
        public ControlSearch Search { get; } = new ControlSearch(SearchId);

        /// <summary>
        /// Gets the quickfilters.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new ControlDataQuickbar("portal-portals-quickfilter")
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServicePortals.Quickfilter>()?.ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ServicePortalSearchFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(new ControlPanel(null, Search, Quickfilter)
            {
                Classes = ["ks-searchbar"]
            });
        }
    }
}
