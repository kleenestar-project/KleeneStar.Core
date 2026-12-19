using KleeneStar.Core.WebFragment.Landing;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;

namespace KleeneStar.Core.WWW.Api._1_.Landing
{
    /// <summary>
    /// Backs the list of <see cref="global::KleeneStar.Core.WWW.Organization.Index"/>: every issue of the organization the caller may read.
    /// The URL is <c>/api/1/landing/organization</c>.
    /// </summary>
    [Title("kleenestar.core:landing.organization.title")]
    [Cache]
    public sealed class Organization : RestApiLandingScope
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Organization()
        {
        }

        /// <summary>
        /// Gets the slice the endpoint answers.
        /// </summary>
        protected override LandingSlice Slice => LandingSlice.Organization;
    }
}
