using KleeneStar.Core.WebFragment.Landing;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;

namespace KleeneStar.Core.WWW.Api._1_.Landing
{
    /// <summary>
    /// Backs the list of <see cref="global::KleeneStar.Core.WWW.Mine.Index"/>: the issues assigned to the caller plus the ones they raised.
    /// The URL is <c>/api/1/landing/mine</c>.
    /// </summary>
    [Title("kleenestar.core:landing.mine.title")]
    [Cache]
    public sealed class Mine : RestApiLandingScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Mine()
        {
        }

        /// <summary>
        /// Gets the slice the endpoint answers.
        /// </summary>
        protected override LandingSlice Slice => LandingSlice.Mine;
    }
}
