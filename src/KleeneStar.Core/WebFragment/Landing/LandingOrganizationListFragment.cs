using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebFragment.Landing
{
    /// <summary>
    /// Lists every issue of the organization the caller may read on <see cref="WWW.Organization.Index"/>.
    /// </summary>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Organization.Index>]
    [Cache]
    public sealed class LandingOrganizationListFragment : LandingScopeListFragment<global::KleeneStar.Core.WWW.Api._1_.Landing.Organization>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The fragment context.</param>
        public LandingOrganizationListFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Gets the slice the page lists.
        /// </summary>
        protected override LandingSlice Slice => LandingSlice.Organization;

        /// <summary>
        /// Gets the resource key of the message shown while the slice is empty.
        /// </summary>
        protected override string EmptyMessage => "kleenestar.core:landing.organization.empty";

        /// <summary>
        /// Gets the icon of the empty state.
        /// </summary>
        protected override IIcon EmptyIcon => new IconBuilding();
    }
}
