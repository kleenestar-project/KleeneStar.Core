using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebUI.WebControl;
using WebExpress.WebUI.WebFragment;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebFragment.HierarchyPath
{
    /// <summary>
    /// Renders the body-level dialog in which the hierarchy paths of a table are managed. The
    /// Quickhierarchy chip opens it through <see cref="ModalId"/>.
    /// </summary>
    /// <remarks>
    /// A page dialog rather than a form dialog, because its content is a master-detail composite
    /// holding forms, not a form: the page dialog fetches the managing page and copies the
    /// element carrying <see cref="HierarchyPathManageFragment.ContentClass"/> into its body,
    /// where the client controllers start through the MutationObserver. It is rendered into
    /// <see cref="SectionBodySecondary"/> on the pages whose tables offer hierarchy paths, so the
    /// overlay sits at body level.
    /// </remarks>
    [Section<SectionBodySecondary>]
    [Scope<global::KleeneStar.Core.WWW.Issues._workspacekey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Assets._workspacekey_.Index>]
    [Scope<global::KleeneStar.Core.WWW.Insight._insightid_.Index>]
    [Cache]
    public sealed class HierarchyPathModalFragment : ControlModalRemotePage, IFragmentControl<ControlModalRemotePage>
    {
        /// <summary>
        /// The id the chip opens the dialog by.
        /// </summary>
        public const string ModalId = "modal-hierarchypaths";

        /// <summary>
        /// Gets the context of the fragment.
        /// </summary>
        public IFragmentContext FragmentContext { get; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The context in which the fragment is used.</param>
        public HierarchyPathModalFragment(IFragmentContext fragmentContext)
            : base(ModalId)
        {
            FragmentContext = fragmentContext;
            Icon = _ => new IconSitemap();
            Header = _ => "kleenestar.core:hierarchypath.manage.title";
            Selector = _ => $".{HierarchyPathManageFragment.ContentClass}";
            Size = _ => TypeModalSize.ExtraLarge;
        }
    }
}
