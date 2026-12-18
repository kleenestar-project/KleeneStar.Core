using KleeneStar.Core.WebFragment.Landing;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;

namespace KleeneStar.Core.WWW.Api._1_.Landing
{
    /// <summary>
    /// Backs the list of <see cref="global::KleeneStar.Core.WWW.Watched.Index"/>: everything the caller is watching.
    /// The URL is <c>/api/1/landing/watched</c>.
    /// </summary>
    [Title("kleenestar.core:landing.watched.title")]
    [Cache]
    public sealed class Watched : RestApiLandingScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Watched()
        {
        }

        /// <summary>
        /// Gets the slice the endpoint answers.
        /// </summary>
        protected override LandingSlice Slice => LandingSlice.Watched;
    }
}
