using KleeneStar.Core.WebParameter;
using WebExpress.WebApp.WebControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebPage;
using WebExpress.WebUI.WebSection;

// the fragment exposes a Quickfilter property of its own, so the endpoint of the same name is
// reached through an alias rather than through a qualified name inside every reference
using AssetQuickfilterApi = KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Quickfilter;

namespace KleeneStar.Core.WebFragment.Object.Assets
{
    /// <summary>
    /// Quickfilter header of the asset overview: offers the personal scope chips
    /// (favorites, assigned to me, created by me, archived) served by the asset
    /// quickfilter endpoint, followed by the filters the users defined, with the chip that
    /// opens the editor for a new one.
    /// </summary>
    [Section<SectionViewHeaderSecondary>]
    [Scope<AssetTabViewFragment>]
    [Cache]
    public sealed class AssetTabViewQuickfilterFragment : FragmentControlViewHeader
    {
        /// <summary>
        /// Represents the unique identifier for the content.
        /// </summary>
        public static readonly string ContentId = "id_A5B6ED48E05A4B27860F4A75DF5FF06D";

        /// <summary>
        /// Gets the quick filter control for the REST-based asset queries.
        /// </summary>
        public ControlDataQuickbar Quickfilter { get; } = new ControlDataQuickbar(ContentId)
        {
            ServiceFactory = _ => DataServiceDescriptor.QueryData(CoreHub.GetUri<AssetQuickfilterApi>().ToString()),

            // the chips a user defined offer this from their own menu; the bar appends the filter
            // they stand for, so one dialog serves them all
            EditAction = renderContext => new ActionModal
            (
                "modal-form",
                CoreHub.GetUri<global::KleeneStar.Core.WWW.Quickfilters.Edit>()
                    .BindParameters(renderContext.Request)
                    .Concat($"?view={AssetQuickfilterApi.DialogView}&context={renderContext.Request?.GetParameter<WorkspaceKeyParameter>()?.Value}"),
                TypeModalSize.Large
            )
        };

        /// <summary>
        /// Gets the chip that opens the dialog in which a new quickfilter is defined.
        /// </summary>
        /// <remarks>
        /// The chip carries no filter and never shows active; the client keeps it at the trailing
        /// edge of the bar. The dialog writes through the quickfilter endpoint, which is served
        /// under the workspace route and takes the workspace from there.
        /// </remarks>
        public ControlQuickfilterItemAdd AddFilter { get; } = new()
        {
            Tooltip = _ => "kleenestar.core:quickfilter.add.label",
            PrimaryAction = renderContext => new ActionModal
            (
                "modal-form",
                CoreHub.GetUri<global::KleeneStar.Core.WWW.Quickfilters.Add>()
                    .BindParameters(renderContext.Request)
                    .Concat($"?view={AssetQuickfilterApi.DialogView}&context={renderContext.Request?.GetParameter<WorkspaceKeyParameter>()?.Value}"),
                TypeModalSize.Large
            )
        };

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public AssetTabViewQuickfilterFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Quickfilter.Add(AddFilter);
            Quickfilter.Add(global::KleeneStar.Core.WebHierarchy.HierarchyPathChip.Build<global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.Table>
            (
                global::KleeneStar.Core.WWW.Api._1_.Assets._workspacekey_.KanbanQuickfilter.ViewKey,
                renderContext => renderContext.Request?.GetParameter<global::KleeneStar.Core.WebParameter.WorkspaceKeyParameter>()?.Value
            ));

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
