using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebRestApi;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebUI.WebPdf;
using WebExpress.WebUI.WebPdf.Element;

namespace KleeneStar.Core.WebReport.Formats
{
    /// <summary>
    /// An editor add-on nobody puts on paper, as the picture it has stored: what the page shows of an
    /// add-on whose plugin is not installed or not active (<c>editor/addons/missing.js</c>).
    /// </summary>
    /// <remarks>
    /// The framework leaves out an add-on no <see cref="IPdfPlugin"/> is registered for, and a class is
    /// registered under one name only. <see cref="Adopt"/> therefore gives such add-ons the name of this
    /// one before the document is converted. No plugin is named here; what counts are the settings
    /// <c>image</c>, <c>alt</c>, <c>width</c> and <c>align</c>.
    /// </remarks>
    [Name(AddonName)]
    public sealed partial class PicturePdfAddon : IPdfPlugin
    {
        /// <summary>
        /// The name the add-ons are handed over under. It is never stored.
        /// </summary>
        public const string AddonName = "ks-picture";

        /// <summary>
        /// The width of an A4 page between its margins, in points, which a share of the width refers
        /// to. A picture is never set wider than what holds it.
        /// </summary>
        private const float LineWidth = 482f;

        /// <summary>
        /// The points a pixel of the file takes: two of them stand for one of the page, which is three
        /// quarters of a point.
        /// </summary>
        private const float PointsPerPixel = 0.375f;

        /// <summary>
        /// Hands the add-ons of a document that have a picture, and that nobody else puts on paper, to
        /// this one.
        /// </summary>
        /// <param name="value">The stored description: an editor document, a workbook or text.</param>
        /// <returns>The document to convert, or the value as given when there is nothing to hand over.</returns>
        public static string Adopt(string value)
        {
            // most documents hold no picture and are not parsed for it
            if (value is null || !value.Contains("\"image\"", StringComparison.Ordinal) || !ProseText.IsDocument(value))
            {
                return value;
            }

            try
            {
                var document = JsonNode.Parse(value);

                return Adopt(document?["doc"]) ? document.ToJsonString() : value;
            }
            catch (JsonException)
            {
                return value;
            }
        }

        /// <summary>
        /// Hands over the add-ons of a node and of everything in it.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <returns>True when there was one.</returns>
        private static bool Adopt(JsonNode node)
        {
            if (node is not JsonObject)
            {
                return false;
            }

            var adopted = false;

            if (Text(node["type"]) == "addon" && node["attrs"] is JsonObject attributes && IsPicture(attributes))
            {
                attributes["name"] = AddonName;
                adopted = true;
            }

            foreach (var child in node["children"] as JsonArray ?? [])
            {
                adopted |= Adopt(child);
            }

            return adopted;
        }

        /// <summary>
        /// Returns whether an add-on is shown by its picture: a block without content of its own.
        /// </summary>
        /// <param name="attributes">The attributes of the add-on.</param>
        /// <returns>True when it has a picture and nobody else puts it on paper.</returns>
        private static bool IsPicture(JsonObject attributes)
        {
            return !Flag(attributes["inline"])
                && !Flag(attributes["container"])
                && attributes["data"] is JsonObject data
                && !string.IsNullOrWhiteSpace(Text(data["image"]))
                && Text(attributes["name"]) is { Length: > 0 } name
                && PdfPluginRegistry.Get(name) is null;
        }

        /// <summary>
        /// Returns the picture. One the reader may not see is left out, like one that is gone.
        /// </summary>
        /// <param name="element">The add-on.</param>
        /// <returns>The blocks of the PDF.</returns>
        public IEnumerable<PdfBlockElement> ConvertBlock(PdfBlockElementPlugin element)
        {
            var content = Read(Setting(element, "image"));

            if (!AttachmentImage.IsImage(content))
            {
                return [];
            }

            return
            [
                new PdfBlockElementImage
                {
                    Data = content,
                    AltText = Setting(element, "alt"),
                    // "NaN" is a number to the parser, and would leave the rest of the page without a place
                    Width = float.TryParse(Setting(element, "width"), CultureInfo.InvariantCulture, out var share) && float.IsFinite(share)
                        ? LineWidth * Math.Clamp(share, 1, 100) / 100
                        : PixelWidth(content) * PointsPerPixel,
                    // on paper no text flows around a picture, it keeps its side
                    Align = Setting(element, "align") switch
                    {
                        "center" => PdfTextAlign.Center,
                        "right" or "wrap-right" => PdfTextAlign.Right,
                        _ => PdfTextAlign.Left
                    }
                }
            ];
        }

        /// <summary>
        /// Reads the attachment an address of this installation names, as visible as the object it
        /// hangs on.
        /// </summary>
        /// <param name="address">The address; null for none.</param>
        /// <returns>The file; null when there is none the reader may see.</returns>
        private static byte[] Read(string address)
        {
            var attachment = Guid.TryParse(IdOfAddress().Match(address ?? string.Empty).Groups[1].Value, out var id)
                ? CoreHub.AttachmentManager.GetAttachment(id)
                : null;

            return attachment is not null && CoreHub.ObjectManager.GetObject(attachment.ObjectId) is not null
                ? attachment.Content
                : null;
        }

        /// <summary>
        /// Returns the width of a PNG, which stands at its beginning.
        /// </summary>
        /// <param name="content">The picture.</param>
        /// <returns>The width in pixels; null for another format, which the PDF sets in its own size.</returns>
        private static float? PixelWidth(byte[] content)
        {
            return AttachmentImage.ContentType(content) == "image/png" && content.Length >= 24
                ? Math.Max(BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(16)), 1)
                : null;
        }

        /// <summary>
        /// Reads a setting of the add-on.
        /// </summary>
        /// <param name="element">The add-on.</param>
        /// <param name="name">The name of the setting.</param>
        /// <returns>The setting; null when it is blank.</returns>
        private static string Setting(PdfBlockElementPlugin element, string name)
        {
            return element.Parameters.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
        }

        /// <summary>
        /// Returns the text of a value.
        /// </summary>
        /// <param name="node">The value.</param>
        /// <returns>The text, or null for anything else.</returns>
        private static string Text(JsonNode node)
        {
            return node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
        }

        /// <summary>
        /// Returns whether a value is set.
        /// </summary>
        /// <param name="node">The value.</param>
        /// <returns>True for true alone.</returns>
        private static bool Flag(JsonNode node)
        {
            return node is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
        }

        /// <summary>
        /// Finds the attachment in a path of this installation; another host is not one.
        /// </summary>
        /// <returns>The expression.</returns>
        [GeneratedRegex(@"^/(?![/\\])[^?#]*\?(?:[^#]*&)?id=([0-9a-fA-F-]{36})(?:[&#]|$)")]
        private static partial Regex IdOfAddress();
    }
}
