using KleeneStar.Core.WebFragment.Landing;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;

namespace KleeneStar.Core.WWW.Api._1_.Landing
{
    /// <summary>
    /// Backs the list of <see cref="global::KleeneStar.Core.WWW.Shared.Index"/>: everything another person has shared with the caller.
    /// The URL is <c>/api/1/landing/shared</c>.
    /// </summary>
    [Title("kleenestar.core:landing.shared.title")]
    [Cache]
    public sealed class Shared : RestApiLandingScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Shared()
        {
        }

        /// <summary>
        /// Gets the slice the endpoint answers.
        /// </summary>
        protected override LandingSlice Slice => LandingSlice.Shared;
    }
}
