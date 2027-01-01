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

namespace KleeneStar.Core.WebFragment.Organizations
{
    /// <summary>
    /// The search and the quickfilters of the organizations.
    /// </summary>
    [Section<SectionViewHeaderPrimary>]
    [Scope<OrganizationViewFragment>]
    [Cache]
    public sealed class OrganizationSearchFragment : FragmentControlViewHeader
    {
        /// <summary>The identifier of the search.</summary>
        public const string SearchId = "organizations-search";

        /// <summary>
        /// Gets the search.
        /// </summary>
        public ControlSearch Search { get; } = new ControlSearch(SearchId);


        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public OrganizationSearchFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(new ControlPanel(null, Search)
            {
                Classes = ["ks-searchbar"]
            });
        }
    }
}
