using KleeneStar.Core.WebUri;

namespace KleeneStar.Core.Test.WebUri
{
    /// <summary>
    /// Provides unit tests for the public address links that leave the page are built on: the
    /// one-time password reset link, the recovery link printed at start and the QR code of an
    /// asset.
    /// </summary>
    /// <remarks>
    /// Such a link is copied, printed or scanned and opened elsewhere, so it has to name an
    /// address that is reachable from outside. The sitemap builds on <c>WebExpress:ExternalUri</c> when
    /// it is set and on the listener binding otherwise - <c>0.0.0.0</c> in the container.
    /// </remarks>
    public class UnitTestPublicAddress
    {
        private const string Page = "/kleenestar/setpassword";

        /// <summary>
        /// Tests that a page the sitemap built on the configured public address is kept, whatever
        /// the request says.
        /// </summary>
        [Fact]
        public void ConfiguredPublicAddressWins()
        {
            var link = Anchor("https://kleenestar.example.org" + Page, "https://kleenestar.example.org/", "http://ks:8080/kleenestar/api/1/identities/passwordresets", "ks:8081");

            Assert.Equal("https://kleenestar.example.org" + Page, link);
        }

        /// <summary>
        /// Tests that without a public address the listener binding is replaced by the origin
        /// the administrator's browser used, mapped port included.
        /// </summary>
        [Fact]
        public void ListenerBindingIsReplacedByTheBrowserOrigin()
        {
            var link = Anchor("http://0.0.0.0:8080" + Page, null, "http://ks:8080/kleenestar/api/1/identities/passwordresets", "ks:8081");

            Assert.Equal("http://ks:8081" + Page, link);
        }

        /// <summary>
        /// Tests that a relative page address is placed at the browser origin.
        /// </summary>
        [Fact]
        public void RelativePageIsPlacedAtTheBrowserOrigin()
        {
            var link = Anchor(Page, "", "http://server/kleenestar/api/1/identities/passwordresets", "server");

            Assert.Equal("http://server" + Page, link);
        }

        /// <summary>
        /// Tests that a missing or malformed <c>Host</c> header falls back to the request's own
        /// authority rather than putting arbitrary text in front of the secret.
        /// </summary>
        /// <param name="host">The header value.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("evil.example/phish")]
        [InlineData("user@evil.example")]
        [InlineData("evil.example?x=")]
        public void UnusableHostHeaderFallsBackToTheRequest(string host)
        {
            var link = Anchor("http://0.0.0.0:8080" + Page, null, "http://ks:8080/kleenestar/api/1/identities/passwordresets", host);

            Assert.Equal("http://ks:8080" + Page, link);
        }

        /// <summary>
        /// Tests that the page address is kept when no request is there to anchor it.
        /// </summary>
        [Fact]
        public void NoRequestKeepsThePage()
        {
            Assert.Equal("http://0.0.0.0:8080" + Page, Anchor("http://0.0.0.0:8080" + Page, null, null, null));
        }

        /// <summary>
        /// Tests that without a request a relative page is placed on the configured public
        /// address, as the recovery link printed at start is.
        /// </summary>
        [Fact]
        public void NoRequestPlacesARelativePageOnThePublicAddress()
        {
            Assert.Equal("https://kleenestar.example.org" + Page, Anchor(Page, "https://kleenestar.example.org/base/", null, null));
        }

        /// <summary>
        /// Tests that without a request and without a public address a relative page stays as
        /// it is.
        /// </summary>
        [Fact]
        public void NoRequestAndNoPublicAddressKeepsARelativePage()
        {
            Assert.Equal(Page, Anchor(Page, null, null, null));
        }

        /// <summary>
        /// Invokes the shared anchoring rule.
        /// </summary>
        private static string Anchor(string page, string externalUri, string requestUri, string requestHost)
        {
            return PublicAddress.Anchor(page, externalUri, requestUri, requestHost);
        }
    }
}
