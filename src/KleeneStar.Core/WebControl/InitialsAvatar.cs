using KleeneStar.Core.WebRestApi;
using System;
using System.Net;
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
            var uri = picture?.Uri?.ToString();

            return string.IsNullOrWhiteSpace(uri) || uri.EndsWith($"/{id}.svg", StringComparison.OrdinalIgnoreCase)
                ? Of(id, name)
                : uri;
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
            var text = WebUtility.HtmlEncode(string.IsNullOrEmpty(initials) ? "?" : initials);
            var color = ObjectBoardProjection.AvatarColor(id);

            var svg =
                "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"150\" height=\"150\" viewBox=\"0 0 150 150\">" +
                $"<rect width=\"150\" height=\"150\" fill=\"{color}\"/>" +
                "<text x=\"75\" y=\"75\" dy=\".35em\" text-anchor=\"middle\" fill=\"#ffffff\" " +
                "font-family=\"Segoe UI, Helvetica, Arial, sans-serif\" font-size=\"64\" font-weight=\"600\">" +
                $"{text}</text></svg>";

            return "data:image/svg+xml;charset=utf-8," + Uri.EscapeDataString(svg);
        }
    }
}
