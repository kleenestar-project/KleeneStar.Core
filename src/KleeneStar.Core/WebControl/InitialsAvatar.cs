using KleeneStar.Core.WebRestApi;
using System;
using System.Xml.Linq;
using WebExpress.WebCore.WebUri;
using WebExpress.WebUI.WebIcon;

namespace KleeneStar.Core.WebControl
{
    /// <summary>
    /// The picture a table row of an account, a group or a tenant is shown under: its own
    /// picture, or its initials where it has none.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The table control draws a row's picture as an image only, so the initials come as an
    /// SVG <c>data:</c> address (the content security policy admits <c>img-src data:</c>). The
    /// letters are <see cref="ObjectBoardProjection.Initials"/> and the colour is
    /// <see cref="ObjectBoardProjection.AvatarColor"/>, so a person looks the same here as on
    /// the boards.
    /// </para>
    /// <para>
    /// The generated mark (<c>CoreHub.GenerateIcon</c>, stored as <c>{id}.svg</c>) is not a
    /// picture anybody chose: it is given to every record created through the UI or the API
    /// and restored when a picture is removed. It counts as no picture and yields the initials
    /// too, as a real upload is stored as <c>{id}-{fingerprint}{extension}</c>
    /// (<c>CoreHub.StoreIcon</c>).
    /// </para>
    /// </remarks>
    public static class InitialsAvatar
    {
        private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

        /// <summary>
        /// Returns the address of the picture of a record, or of its initials where it carries
        /// none or only its generated mark.
        /// </summary>
        /// <param name="picture">The picture of the record. May be null.</param>
        /// <param name="id">The id of the record.</param>
        /// <param name="name">The display name of the record.</param>
        /// <returns>The address of the picture to show.</returns>
        public static string Resolve(ImageIcon picture, Guid id, string name)
        {
            return ResolveIcon(picture, id, name).Uri.ToString();
        }

        /// <summary>
        /// Returns the picture of a record as an icon, or its initials where it carries none or
        /// only its generated mark.
        /// </summary>
        /// <param name="picture">The picture of the record. May be null.</param>
        /// <param name="id">The id of the record.</param>
        /// <param name="name">The display name of the record.</param>
        /// <returns>The icon to show.</returns>
        public static ImageIcon ResolveIcon(ImageIcon picture, Guid id, string name)
        {
            var uri = picture?.Uri?.ToString();

            return string.IsNullOrWhiteSpace(uri) || uri.EndsWith($"/{id}.svg", StringComparison.OrdinalIgnoreCase)
                ? new ImageIcon(new UriData(Of(id, name)))
                : picture;
        }

        /// <summary>
        /// Returns the address of an image showing the initials of a name on the colour of
        /// the record.
        /// </summary>
        /// <param name="id">The id of the record, which chooses the colour.</param>
        /// <param name="name">The display name of the record.</param>
        /// <returns>An SVG <c>data:</c> address.</returns>
        public static string Of(Guid id, string name)
        {
            var initials = ObjectBoardProjection.Initials(name);
            var svg = new XElement(Svg + "svg",
                new XAttribute("width", 150),
                new XAttribute("height", 150),
                new XAttribute("viewBox", "0 0 150 150"),
                new XElement(Svg + "rect",
                    new XAttribute("width", 150),
                    new XAttribute("height", 150),
                    new XAttribute("fill", ObjectBoardProjection.AvatarColor(id))),
                new XElement(Svg + "text",
                    new XAttribute("x", 75),
                    new XAttribute("y", 75),
                    new XAttribute("dy", ".35em"),
                    new XAttribute("text-anchor", "middle"),
                    new XAttribute("fill", "#ffffff"),
                    new XAttribute("font-family", "Segoe UI, Helvetica, Arial, sans-serif"),
                    new XAttribute("font-size", 64),
                    new XAttribute("font-weight", 600),
                    string.IsNullOrEmpty(initials) ? "?" : initials));

            return "data:image/svg+xml;charset=utf-8," + Uri.EscapeDataString(svg.ToString(SaveOptions.DisableFormatting));
        }
    }
}
