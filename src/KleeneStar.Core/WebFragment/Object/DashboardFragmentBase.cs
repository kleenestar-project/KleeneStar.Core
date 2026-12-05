using KleeneStar.Core.WebParameter;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebCore.WebEndpoint;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Object
{
    /// <summary>
    /// Hosts a dashboard and its shared object search and quickbar within one tab.
    /// </summary>
    public abstract class DashboardFragmentBase : FragmentControlDataDashboard
    {
        private readonly ControlAdvancedSearch _search;
        private readonly ControlDataQuickbar _quickbar;

        /// <summary>
        /// Initializes the dashboard and the query controls for its tab.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        /// <param name="search">The search configured for the tab's objects.</param>
        /// <param name="quickbar">The quickbar configured for the tab's filters.</param>
        protected DashboardFragmentBase(IFragmentContext fragmentContext, ControlAdvancedSearch search, ControlDataQuickbar quickbar)
            : base(fragmentContext)
        {
            _search = search;
            _quickbar = quickbar;
            Fill = _ => true;
            EditableColumn = _ => true;
            MovableColumn = _ => true;
            DeletableColumn = _ => true;
            AddableColumn = _ => true;
            AddableWidget = _ => true;
            ConfigurableWidget = _ => true;
            MenuTarget = _ => SlotTarget.TabToolbar;
        }

        /// <summary>
        /// Renders the search and the quickbar above the board and binds the board to them.
        /// </summary>
        /// <remarks>
        /// The board follows them through the framework's binds (<see cref="BindSearch"/>,
        /// <see cref="BindQuickbar"/>, scoped to the tab by its pane) and hands their query to
        /// the widgets registered as queryable; it marks itself <c>wx-dashboard-queryable</c>
        /// while it holds one, which shows the query surface (<c>kleenestar.css</c>). Its own
        /// service island is pointed at the board endpoint of the tab.
        /// </remarks>
        /// <param name="renderContext">The current render context.</param>
        /// <param name="visualTree">The visual tree of the control.</param>
        /// <returns>The dashboard and its query controls, or <see langword="null"/> when the fragment is unavailable.</returns>
        public override IHtmlNode Render(IRenderControlContext renderContext, IVisualTreeControl visualTree)
        {
            if (!FragmentContext.Conditions.Check(renderContext?.Request))
            {
                return null;
            }

            var board = base.Render(renderContext, visualTree);

            // the target is resolved within the board, so only its own island is pointed at it
            new Binding()
                .Add(new BindSearch() { Source = _search.Id })
                .Add(new BindQuickbar())
                .Add(new BindTemplate().Add("boardservice", TypeBindMode.Attr, target: ":scope > wx-service", name: "base-uri"))
                .ApplyUserAttributes(board);

            var header = new HtmlElementTextContentDiv(_search.Render(renderContext, visualTree), _quickbar.Render(renderContext, visualTree))
            {
                Class = "ks-dashboard-query"
            };

            return new HtmlElementTextContentDiv(header, board)
            {
                Class = "ks-dashboard"
            };
        }

        /// <summary>
        /// Builds a workspace dashboard's quickbar using the same filters and editor as its Kanban view.
        /// </summary>
        /// <typeparam name="TEndpoint">The quickfilter endpoint for the dashboard's object kind.</typeparam>
        /// <param name="id">The element identifier of the quickbar.</param>
        /// <param name="viewKey">The view key under which the filters are stored.</param>
        /// <returns>The quickbar.</returns>
        protected static ControlDataQuickbar WorkspaceQuickbar<TEndpoint>(string id, string viewKey)
            where TEndpoint : IEndpoint
        {
            var quickbar = new ControlDataQuickbar(id)
            {
                ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<TEndpoint>().ToString()),
                EditAction = context => new ActionModal("modal-form",
                    CoreHub.GetUri<global::KleeneStar.Core.WWW.Quickfilters.Edit>().BindParameters(context.Request)
                        .Concat(QuickfilterQuery(context, viewKey)), TypeModalSize.Large)
            };

            quickbar.Add(new ControlQuickfilterItemAdd
            {
                Tooltip = _ => "kleenestar.core:quickfilter.add.label",
                PrimaryAction = context => new ActionModal("modal-form",
                    CoreHub.GetUri<global::KleeneStar.Core.WWW.Quickfilters.Add>().BindParameters(context.Request)
                        .Concat(QuickfilterQuery(context, viewKey)), TypeModalSize.Large)
            });

            return quickbar;
        }

        /// <summary>
        /// Addresses the filter editor with the workspace and the view that own its filters.
        /// </summary>
        /// <param name="context">The current render context.</param>
        /// <param name="viewKey">The view key of the quickbar.</param>
        /// <returns>The editor's query string.</returns>
        private static string QuickfilterQuery(IRenderControlContext context, string viewKey)
        {
            return $"?view={viewKey}&context={context.Request?.GetParameter<WorkspaceKeyParameter>()?.Value}";
        }
    }
}
