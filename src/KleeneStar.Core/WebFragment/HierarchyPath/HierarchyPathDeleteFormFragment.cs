using WebExpress.WebApp.WebData;
using WebExpress.WebApp.WebFragment;
using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;

namespace KleeneStar.Core.WebFragment.HierarchyPath
{
    /// <summary>
    /// Asks before a hierarchy path is removed. The endpoint removes only the caller's own path.
    /// </summary>
    /// <remarks>
    /// The form carries <see cref="FormClass"/>, by which the managing dialog hears that one of
    /// its paths is gone and reloads its list.
    /// </remarks>
    [Title("kleenestar.core:hierarchypath.delete.title")]
    [Section<SectionContentPreferences>]
    [Scope<global::KleeneStar.Core.WWW.HierarchyPaths.Delete>]
    [Cache]
    public sealed class HierarchyPathDeleteFormFragment : FragmentControlDataFormDelete
    {
        /// <summary>
        /// The class marking the form. The form dialog keeps only the classes that begin with
        /// <c>wx</c>.
        /// </summary>
        public const string FormClass = "wx-kleenestar-hierarchypath-delete";

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context of the fragment.</param>
        public HierarchyPathDeleteFormFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
            Classes = [FormClass];
            ServiceFactory = renderContext => DataServiceDescriptor.FormData(HierarchyPathService.Resolve(renderContext));
            ItemId = renderContext => renderContext?.Request?.GetParameter("id")?.Value;
        }
    }
}
