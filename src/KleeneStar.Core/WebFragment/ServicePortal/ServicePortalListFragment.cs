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
    /// The portals as a list, the chosen one beside it.
    /// </summary>
    [Section<SectionViewItemPrimary>]
    [Scope<ServicePortalViewFragment>]
    [Order(2)]
    [Cache]
    public sealed class ServicePortalListFragment : FragmentControlViewItem
    {
        /// <summary>
        /// Gets the list and its detail.
        /// </summary>
        public ListDetailControl List { get; } = new ListDetailControl()
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServicePortals.List>()?.ToString()),
            Bind = _ => new Binding()
                .Add(new BindSearch() { Source = ServicePortalSearchFragment.SearchId })
                .Add(new BindQuickbar())
                .Add(new BindPaging() { Source = ServicePortalPaginationFragment.PaginationId })
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ServicePortalListFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Icon = _ => new IconList();
            Title = _ => "kleenestar.core:view.list.title";
            Add(List);
        }
    }
}
