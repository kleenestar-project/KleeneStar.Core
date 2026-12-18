using WebExpress.WebApp.WebSection;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebFragment;
using WebExpress.WebCore.WebIcon;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebFragment.Landing
{
    /// <summary>
    /// Lists what the caller is watching on <see cref="WWW.Watched.Index"/>.
    /// </summary>
    [Section<SectionContentPrimary>]
    [Scope<global::KleeneStar.Core.WWW.Watched.Index>]
    [Cache]
    public sealed class LandingWatchedListFragment : LandingScopeListFragment<global::KleeneStar.Core.WWW.Api._1_.Landing.Watched>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="fragmentContext">The fragment context.</param>
        public LandingWatchedListFragment(IFragmentContext fragmentContext)
            : base(fragmentContext)
        {
        }

        /// <summary>
        /// Gets the slice the page lists.
        /// </summary>
        protected override LandingSlice Slice => LandingSlice.Watched;

        /// <summary>
        /// Gets the resource key of the message shown while the slice is empty.
        /// </summary>
        protected override string EmptyMessage => "kleenestar.core:landing.watched.empty";

        /// <summary>
        /// Gets the icon of the empty state.
        /// </summary>
        protected override IIcon EmptyIcon => new IconEye();
    }
}
