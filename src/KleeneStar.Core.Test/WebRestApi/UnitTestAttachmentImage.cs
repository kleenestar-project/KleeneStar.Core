using KleeneStar.Core.WebRestApi;
using System.Text;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Provides unit tests for recognising a picture among attachments by its leading bytes,
    /// which decides whether the attachment card shows a preview and the type it is served under.
    /// </summary>
    public class UnitTestAttachmentImage
    {
        /// <summary>
        /// Tests that the raster formats a browser draws are recognised by their signature.
        /// </summary>
        /// <param name="hex">The leading bytes, hexadecimal.</param>
        /// <param name="expected">The expected content type.</param>
        [Theory]
        [InlineData("89504E470D0A1A0A0000000D49484452", "image/png")]
        [InlineData("FFD8FFE000104A4649460001", "image/jpeg")]
        [InlineData("FFD8FFE1001845786966000049492A00", "image/jpeg")]
        [InlineData("474946383961010001008000", "image/gif")]
        [InlineData("474946383761010001008000", "image/gif")]
        [InlineData("524946462400000057454250565038", "image/webp")]
        [InlineData("424D3E000000000000003E000000280000000100", "image/bmp")]
        public void RasterPicturesAreRecognised(string hex, string expected)
        {
            Assert.Equal(expected, AttachmentImage.ContentType(Pad(Convert.FromHexString(hex))));
        }

        /// <summary>
        /// Tests that payloads which are no picture - text, documents, an SVG, a text that only
        /// begins like a bitmap, an empty or missing payload - carry no preview.
        /// </summary>
        /// <param name="text">The payload as text.</param>
        [Theory]
        [InlineData("KleeneStar attachment\r\nphoto.jpg\r\n")]
        [InlineData("%PDF-1.7\n%âãÏÓ\n")]
        [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>")]
        [InlineData("BMW service report for the company car")]
        [InlineData("RIFF....WAVEfmt ")]
        [InlineData("")]
        public void OtherPayloadsAreNoPicture(string text)
        {
            var content = Encoding.UTF8.GetBytes(text);

            Assert.Null(AttachmentImage.ContentType(content));
            Assert.False(AttachmentImage.IsImage(content));
        }

        /// <summary>
        /// Tests that a missing payload, as seeded rows from before the content column carry, is
        /// no picture.
        /// </summary>
        [Fact]
        public void MissingPayloadIsNoPicture()
        {
            Assert.Null(AttachmentImage.ContentType(null));
        }

        /// <summary>
        /// Tests that a file read without its payload is announced as a picture by its stored
        /// type or, when the type says nothing, by its extension.
        /// </summary>
        /// <param name="contentType">The stored type.</param>
        /// <param name="fileName">The file name.</param>
        /// <param name="expected">Whether a preview is asked for.</param>
        [Theory]
        [InlineData("application/octet-stream", "20210808_143929.jpg", true)]
        [InlineData("application/octet-stream", "SCAN.JPEG", true)]
        [InlineData(null, "shelf.png", true)]
        [InlineData("image/webp", "photo", true)]
        [InlineData("image/svg+xml", "logo.svg", false)]
        [InlineData("application/octet-stream", "logo.svg", false)]
        [InlineData("application/pdf", "manual.pdf", false)]
        [InlineData("text/plain", "notes.txt", false)]
        [InlineData(null, null, false)]
        public void UnreadFilesAreAnnouncedByTypeOrName(string contentType, string fileName, bool expected)
        {
            Assert.Equal(expected, AttachmentImage.IsAnnounced(contentType, fileName));
        }

        /// <summary>
        /// Lengthens a signature to the size of a real file header.
        /// </summary>
        /// <param name="head">The leading bytes.</param>
        /// <returns>The bytes, padded with zeros to at least 32.</returns>
        private static byte[] Pad(byte[] head)
        {
            var content = new byte[Math.Max(32, head.Length)];
            head.CopyTo(content, 0);

            return content;
        }
    }
}
