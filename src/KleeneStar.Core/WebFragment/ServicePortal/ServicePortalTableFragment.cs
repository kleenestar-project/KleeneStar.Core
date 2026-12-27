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
    /// The portals as a table.
    /// </summary>
    [Section<SectionViewItemPrimary>]
    [Scope<ServicePortalViewFragment>]
    [Order(1)]
    [Cache]
    public sealed class ServicePortalTableFragment : FragmentControlViewItem
    {
        /// <summary>
        /// Gets the table.
        /// </summary>
        public ControlDataTable Table { get; } = new ControlDataTable("portal-portals-table")
        {
            ServiceFactory = _ => DataServiceDescriptor.TableData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServicePortals.Table>()?.ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ServicePortalTableFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Icon = _ => new IconTable();
            Title = _ => "kleenestar.core:view.table.title";
            Table.Fill = _ => true;
            Table.EmptyText = _ => "kleenestar.core:serviceportal.empty";
            Table.Bind = _ => new Binding()
                .Add(new BindSearch() { Source = ServicePortalSearchFragment.SearchId })
                .Add(new BindQuickbar())
                .Add(new BindPaging() { Source = ServicePortalPaginationFragment.PaginationId });
            Add(Table);
        }
    }
}
