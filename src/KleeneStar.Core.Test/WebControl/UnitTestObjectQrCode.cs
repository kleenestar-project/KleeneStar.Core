using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebControl
{
    /// <summary>
    /// Provides unit tests for the QR code of an asset: which objects carry one and the address
    /// it encodes.
    /// </summary>
    /// <remarks>
    /// The code is printed on labels and scanned by phones, so it has to name an address that
    /// is reachable from outside. The sitemap builds on <c>WebExpress:ExternalUri</c> when it is
    /// set and on the listener binding otherwise - <c>0.0.0.0</c> in the container.
    /// </remarks>
    public class UnitTestObjectQrCode
    {
        private const string Page = "/kleenestar/asset/INV-77";

        /// <summary>
        /// Tests that only assets carry a QR code, whatever the case of the stored kind.
        /// </summary>
        /// <param name="kind">The stored kind.</param>
        /// <param name="expected">Whether the object carries a code.</param>
        [Theory]
        [InlineData("asset", true)]
        [InlineData("Asset", true)]
        [InlineData("issue", false)]
        [InlineData("document", false)]
        [InlineData("blog", false)]
        [InlineData(null, false)]
        public void OnlyAssetsCarryACode(string kind, bool expected)
        {
            var @object = new Model.Entities.Object { Kind = kind };

            Assert.Equal(expected, ObjectQrCode.Applies(@object));
        }

        /// <summary>
        /// Tests that a missing object carries no code.
        /// </summary>
        [Fact]
        public void NoObjectCarriesNoCode()
        {
            Assert.False(ObjectQrCode.Applies(null));
            Assert.Null(ObjectQrCode.Create("qr", null, null, 3));
        }

        /// <summary>
        /// Tests that a page the sitemap built on the configured public address is kept.
        /// </summary>
        [Fact]
        public void ConfiguredPublicAddressWins()
        {
            var address = ObjectQrCode.Anchor("https://kleenestar.example.org" + Page, "https://kleenestar.example.org/", "http://ks:8080/kleenestar/issue/INV-77/preview", "ks:8081");

            Assert.Equal("https://kleenestar.example.org" + Page, address);
        }

        /// <summary>
        /// Tests that without a public address the listener binding is replaced by the origin the
        /// reader's browser used, mapped port included.
        /// </summary>
        [Fact]
        public void ListenerBindingIsReplacedByTheBrowserOrigin()
        {
            var address = ObjectQrCode.Anchor("http://0.0.0.0:8080" + Page, null, "http://ks:8080/kleenestar/issue/INV-77/preview", "ks:8081");

            Assert.Equal("http://ks:8081" + Page, address);
        }

        /// <summary>
        /// Tests that a relative page address is placed at the browser origin.
        /// </summary>
        [Fact]
        public void RelativePageIsPlacedAtTheBrowserOrigin()
        {
            var address = ObjectQrCode.Anchor(Page, "", "http://server/kleenestar/asset/INV-77", "server");

            Assert.Equal("http://server" + Page, address);
        }

        /// <summary>
        /// Tests that a malformed <c>Host</c> header falls back to the request's own authority.
        /// </summary>
        /// <param name="host">The header value.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("evil.example/path")]
        [InlineData("user@evil.example")]
        public void MalformedHostFallsBackToTheRequestAuthority(string host)
        {
            var address = ObjectQrCode.Anchor("http://0.0.0.0:8080" + Page, null, "http://ks:8080/kleenestar/asset/INV-77", host);

            Assert.Equal("http://ks:8080" + Page, address);
        }

        /// <summary>
        /// Tests that without a request the sitemap's address is kept as it is.
        /// </summary>
        [Fact]
        public void WithoutRequestThePageIsKept()
        {
            Assert.Equal("http://0.0.0.0:8080" + Page, ObjectQrCode.Anchor("http://0.0.0.0:8080" + Page, null, null, null));
        }
    }
}
