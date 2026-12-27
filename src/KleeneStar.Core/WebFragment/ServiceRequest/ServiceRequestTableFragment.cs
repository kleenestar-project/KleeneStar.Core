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
    /// The service requests as a table.
    /// </summary>
    [Section<SectionViewItemPrimary>]
    [Scope<ServiceRequestViewFragment>]
    [Order(1)]
    [Cache]
    public sealed class ServiceRequestTableFragment : FragmentControlViewItem
    {
        /// <summary>
        /// Gets the table.
        /// </summary>
        public ControlDataTable Table { get; } = new ControlDataTable("portal-servicerequest-table")
        {
            ServiceFactory = _ => DataServiceDescriptor.TableData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.ServiceRequests.Table>()?.ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public ServiceRequestTableFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Icon = _ => new IconTable();
            Title = _ => "kleenestar.core:view.table.title";
            Table.Fill = _ => true;
            Table.EmptyText = _ => "kleenestar.core:servicerequest.empty";
            Table.Bind = _ => new Binding()
                .Add(new BindSearch() { Source = ServiceRequestSearchFragment.SearchId })
                .Add(new BindQuickbar())
                .Add(new BindPaging() { Source = ServiceRequestPaginationFragment.PaginationId });
            Add(Table);
        }
    }
}
