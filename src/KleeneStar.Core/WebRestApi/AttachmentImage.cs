using System;
using System.Buffers.Binary;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Tells whether the payload of an attachment is a picture a browser draws, and which one,
    /// from its leading bytes.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The stored content type is no evidence: an imported file, and every upload whose
    /// browser did not name a type, is kept as <c>application/octet-stream</c>, and the file
    /// name is whatever the uploader called it. The signature of the payload is what the file
    /// is. It also decides the type the preview is served under, which matters because the
    /// server sends <c>X-Content-Type-Options: nosniff</c>: a picture answered under its
    /// stored type would not be drawn at all.
    /// </para>
    /// <para>
    /// Only raster formats are recognised. An SVG is a document that can carry script, and
    /// opened from its own address it would run in the application's origin; it keeps its
    /// glyph and is offered for download only.
    /// </para>
    /// </remarks>
    public static class AttachmentImage
    {
        /// <summary>
        /// Returns the content type of the picture the payload holds, or <see langword="null"/>
        /// when it holds none a preview can show.
        /// </summary>
        /// <param name="content">The payload. May be null or empty.</param>
        /// <returns>The content type, for example <c>image/png</c>, or <see langword="null"/>.</returns>
        public static string ContentType(byte[] content)
        {
            if (content is null || content.Length < 12)
            {
                return null;
            }

            var head = content.AsSpan(0, 12);

            if (head.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            {
                return "image/png";
            }

            if (head.StartsWith<byte>([0xFF, 0xD8, 0xFF]))
            {
                return "image/jpeg";
            }

            if (head.StartsWith("GIF87a"u8) || head.StartsWith("GIF89a"u8))
            {
                return "image/gif";
            }

            if (head.StartsWith("RIFF"u8) && head[8..].SequenceEqual("WEBP"u8))
            {
                return "image/webp";
            }

            if (IsBitmap(content))
            {
                return "image/bmp";
            }

            return null;
        }

        /// <summary>
        /// Returns whether the payload is a Windows bitmap. Two letters alone would claim every
        /// text that begins with them, so the reserved words of the file header must be zero
        /// and the size of the info header one of the defined variants.
        /// </summary>
        /// <param name="content">The payload, at least twelve bytes long.</param>
        /// <returns><see langword="true"/> for a bitmap.</returns>
        private static bool IsBitmap(byte[] content)
        {
            if (content.Length < 18 || !content.AsSpan().StartsWith("BM"u8))
            {
                return false;
            }

            if (content[6] != 0 || content[7] != 0 || content[8] != 0 || content[9] != 0)
            {
                return false;
            }

            var infoSize = BinaryPrimitives.ReadUInt32LittleEndian(content.AsSpan(14, 4));

            return infoSize is 12 or 40 or 52 or 56 or 64 or 108 or 124;
        }

        /// <summary>
        /// Returns whether an attachment whose payload was not read is announced as a picture a
        /// preview can show, by its stored type or, since imports and many uploads store none,
        /// by the extension of its name.
        /// </summary>
        /// <remarks>
        /// The file lists read attachments without their payload, so they go by what the file
        /// claims to be. The claim only decides that a preview is asked for: the preview
        /// resource reads the payload and refuses one that is no picture, and the list then
        /// falls back to the glyph.
        /// </remarks>
        /// <param name="contentType">The stored content type. May be null.</param>
        /// <param name="fileName">The file name. May be null.</param>
        /// <returns><see langword="true"/> when the file announces a raster picture.</returns>
        public static bool IsAnnounced(string contentType, string fileName)
        {
            var type = contentType?.Trim().ToLowerInvariant();

            if (type is "image/png" or "image/jpeg" or "image/pjpeg" or "image/gif" or "image/webp" or "image/bmp")
            {
                return true;
            }

            var extension = System.IO.Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();

            return extension is ".png" or ".jpg" or ".jpeg" or ".jfif" or ".jpe" or ".gif" or ".webp" or ".bmp";
        }

        /// <summary>
        /// Returns whether the payload holds a picture a preview can show.
        /// </summary>
        /// <param name="content">The payload. May be null or empty.</param>
        /// <returns><see langword="true"/> for a recognised raster picture.</returns>
        public static bool IsImage(byte[] content)
        {
            return ContentType(content) is not null;
        }
    }
}
