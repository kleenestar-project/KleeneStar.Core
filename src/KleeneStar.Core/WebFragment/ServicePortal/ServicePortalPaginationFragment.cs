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
    /// The pager of the portals.
    /// </summary>
    [Section<SectionViewFooterPrimary>]
    [Scope<ServicePortalViewFragment>]
    [Cache]
    public sealed class ServicePortalPaginationFragment : FragmentControlViewFooter
    {
        /// <summary>The identifier of the pager.</summary>
        public const string PaginationId = "portal-portals-pagination";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ServicePortalPaginationFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(new ControlPagination(PaginationId));
        }
    }
}
