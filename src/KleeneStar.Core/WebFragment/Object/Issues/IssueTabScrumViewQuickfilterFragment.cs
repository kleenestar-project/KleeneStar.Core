using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;
using WebExpress.WebUI.WebSection;

namespace KleeneStar.Core.WebFragment.Object.Issues
{
    /// <summary>
    /// Offers personal scopes and saved quickfilters in the shared Scrum view header.
    /// </summary>
    /// <remarks>
    /// Registered as a view header rather than inside the board view item, so the chips are
    /// shown for the board and the backlog alike.
    /// </remarks>
    [Section<SectionViewHeaderSecondary>]
    [Scope<IssueTabScrumViewFragment>]
    [Cache]
    public sealed class IssueTabScrumViewQuickfilterFragment : FragmentControlViewHeader
    {
        /// <summary>
        /// Represents the unique identifier for the content used in the application.
        /// </summary>
        public static readonly string ContentId = "id_3E8B5D2C9A1F42B7C4D6E0F8A9B3C1D5";

        /// <summary>
        /// Gets the quickfilter control offering personal scopes and saved filters.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new ControlDataQuickbar(ContentId)
        {
            // the chips a user defined offer this from their own menu; the bar appends the
            // filter they stand for, and the tab binding the tab (v)
            EditAction = renderContext => new ActionModal("modal-form", DialogUri<global::KleeneStar.Core.WWW.Quickfilters.Edit>(renderContext), TypeModalSize.Large)
        }.DataService<WWW.Api._1_.Objects._workspacekey_.ScrumSprintQuickfilter>();

        /// <summary>
        /// Gets the chip that opens the dialog for adding a quickfilter.
        /// </summary>
        public ControlQuickfilterItemAdd AddFilter { get; } = new()
        {
            Tooltip = _ => "kleenestar.core:quickfilter.add.label",
            PrimaryAction = renderContext => new ActionModal("modal-form", DialogUri<global::KleeneStar.Core.WWW.Quickfilters.Add>(renderContext), TypeModalSize.Large)
        };

        /// <summary>
        /// Returns the address of a quickfilter dialog for the bar. The filters are those of the
        /// issue overview's key narrowed to the tab, so the dialog writes through the issue
        /// overview's endpoint; the tab binding adds the tab (v) when the pane is built.
        /// </summary>
        /// <typeparam name="TDialog">The dialog page.</typeparam>
        /// <param name="renderContext">The context the bar is rendered in.</param>
        /// <returns>The address of the dialog.</returns>
        private static WebExpress.WebCore.WebUri.IUri DialogUri<TDialog>(IRenderControlContext renderContext)
            where TDialog : WebExpress.WebCore.WebEndpoint.IEndpoint
        {
            var view = WWW.Api._1_.Issues._workspacekey_.Quickfilter.ViewKey;
            var workspaceKey = renderContext.Request?.GetParameter<KleeneStar.Core.WebParameter.WorkspaceKeyParameter>()?.Value;

            return CoreHub.GetUri<TDialog>()
                .BindParameters(renderContext.Request)
                .Concat($"?view={view}&context={workspaceKey}");
        }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public IssueTabScrumViewQuickfilterFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            // writing the chip selection into the shared state re-queries the board
            // resource; the backlog reads the same state on its next load. the cast picks
            // the writing-surface overload of Resource<T> — without it the compiler settles
            // on the ControlDataList one and fails on the receiver type.
            ((IViewStateModelBound)Quickfilter).Resource<IssueSprintBoardResource>().Model("filter");

            Quickfilter.Add(AddFilter);
            Add(Quickfilter);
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
