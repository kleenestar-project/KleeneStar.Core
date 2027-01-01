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

namespace KleeneStar.Core.WebFragment.ServiceRequest
{
    /// <summary>
    /// The search and the quickfilters of the service requests.
    /// </summary>
    [Section<SectionViewHeaderPrimary>]
    [Scope<ServiceRequestViewFragment>]
    [Cache]
    public sealed class ServiceRequestSearchFragment : FragmentControlViewHeader
    {
        /// <summary>The identifier of the search.</summary>
        public const string SearchId = "portal-servicerequest-search";

        /// <summary>
        /// Gets the search.
        /// </summary>
        public ControlSearch Search { get; } = new ControlSearch(SearchId);

        /// <summary>
        /// Gets the quickfilters.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new ControlDataQuickbar("portal-servicerequest-quickfilter")
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServiceRequests.Quickfilter>()?.ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ServiceRequestSearchFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(new ControlPanel(null, Search, Quickfilter)
            {
                Classes = ["ks-searchbar"]
            });
        }
    }
}
