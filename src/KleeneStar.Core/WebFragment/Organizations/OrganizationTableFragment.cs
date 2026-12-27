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
    /// The organizations as a table.
    /// </summary>
    [Section<SectionViewItemPrimary>]
    [Scope<OrganizationViewFragment>]
    [Order(1)]
    [Cache]
    public sealed class OrganizationTableFragment : FragmentControlViewItem
    {
        /// <summary>
        /// Gets the table.
        /// </summary>
        public ControlDataTable Table { get; } = new ControlDataTable("organizations-table")
        {
            ServiceFactory = _ => DataServiceDescriptor.TableData(CoreHub.GetUri<global::KleeneStar.Core.WWW.Api._1_.Organizations.Table>()?.ToString())
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public OrganizationTableFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Icon = _ => new IconTable();
            Title = _ => "kleenestar.core:view.table.title";
            Table.Fill = _ => true;
            Table.EmptyText = _ => "kleenestar.core:organization.empty";
            Table.Bind = _ => new Binding()
                .Add(new BindSearch() { Source = OrganizationSearchFragment.SearchId })
                .Add(new BindPaging() { Source = OrganizationPaginationFragment.PaginationId });
            Add(Table);
        }
    }
}
