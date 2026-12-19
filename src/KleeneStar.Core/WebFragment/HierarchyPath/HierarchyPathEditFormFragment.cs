using KleeneStar.Core.WebControl;
using WebExpress.WebApp.WebApiControl;
using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebHtml;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.HierarchyPath
{
    /// <summary>
    /// The form of the dialog changing a hierarchy path the caller defined; the levels editor
    /// offers to remove it.
    /// </summary>
    [Title("kleenestar.core:hierarchypath.edit.title")]
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.HierarchyPaths.Edit>]
    [Cache]
    public sealed class HierarchyPathEditFormFragment : FragmentControlDataFormEdit
    {
        /// <summary>
        /// Gets the name.
        /// </summary>
        public ControlFormItemInputText PathName { get; } = HierarchyPathFormItems.BuildName();

        /// <summary>
        /// Gets the levels editor.
        /// </summary>
        public HierarchyPathInput Levels { get; } = HierarchyPathFormItems.BuildLevels();

        /// <summary>
        /// Gets the choice of the accounts and groups the path is shared with for viewing.
        /// </summary>
        public ControlDataFormItemInputSelection ShareView { get; } = HierarchyPathFormItems.BuildShareView();

        /// <summary>
        /// Gets the choice of the accounts and groups the path is shared with for editing.
        /// </summary>
        public ControlDataFormItemInputSelection ShareEdit { get; } = HierarchyPathFormItems.BuildShareEdit();

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public HierarchyPathEditFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Add(HierarchyPathFormItems.BuildTabs(PathName, Levels, ShareView, ShareEdit));

            ServiceFactory = renderContext => DataServiceDescriptor.FormData(HierarchyPathService.Resolve(renderContext));

            // the chip appends the path it stands for to the address it was authored with
            ItemId = renderContext => renderContext?.Request?.GetParameter("id")?.Value;
        }

        /// <summary>
        /// Renders the form.
        /// </summary>
        /// <param name="renderContext">The render context.</param>
        /// <param name="visualTree">The visual tree.</param>
        /// <returns>The form.</returns>
        public override IHtmlNode Render(IRenderControlFormContext renderContext, IVisualTreeControl visualTree)
        {
            return base.Render(renderContext, visualTree);
        }
    }
}
