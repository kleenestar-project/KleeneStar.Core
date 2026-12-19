using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.Test.WebControl
{
    /// <summary>
    /// Provides unit tests for the QR code of an asset: which objects carry one. The address it
    /// encodes is the shared public address (<c>UnitTestPublicAddress</c>).
    /// </summary>
    public class UnitTestObjectQrCode
    {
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
    }
}
