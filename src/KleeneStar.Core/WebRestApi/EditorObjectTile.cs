using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebDashboard.Widgets;
using System;
using System.Globalization;
using System.Linq;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// What a tile of the editor's add-ons shows of an object beside what a row of a list shows:
    /// the opening of its description, a picture, and who created it when.
    /// </summary>
    /// <param name="Text">The opening of the description, or <see langword="null"/> without words.</param>
    /// <param name="Image">The address of the first picture of the description, or <see langword="null"/>.</param>
    /// <param name="Created">The moment of the creation in UTC, which the reader's browser formats.</param>
    /// <param name="Creator">The name of the creator, or <see langword="null"/>.</param>
    public sealed record EditorObjectTile(string Text, string Image, string Created, string Creator)
    {
        /// <summary>
        /// Reads what a tile shows of an object.
        /// </summary>
        /// <param name="object">The object, which the reader may read.</param>
        /// <returns>What the tile shows.</returns>
        public static EditorObjectTile Of(Model.Entities.Object @object)
        {
            var creator = @object.CreatorId is Guid id ? CoreHub.IdentityManager.GetIdentity(id) : null;

            return new EditorObjectTile
            (
                TextOf(@object.Description),
                ImageOf(@object.Description),
                DateTime.SpecifyKind(@object.Created, DateTimeKind.Utc).ToString("o", CultureInfo.InvariantCulture),
                creator?.Name ?? creator?.UserName
            );
        }

        /// <summary>
        /// Returns the opening of a description. The cells of a spreadsheet are no sentence.
        /// </summary>
        /// <param name="description">The stored description.</param>
        /// <returns>The opening, or <see langword="null"/>.</returns>
        private static string TextOf(string description)
        {
            return WorkbookText.IsWorkbook(description) ? null : ObjectWidgetText.Shorten(ProseText.ToPlainText(description));
        }

        /// <summary>
        /// Returns the first picture of a description that has an address. One written into the
        /// document itself would travel with every answer in its full size.
        /// </summary>
        /// <param name="description">The stored description.</param>
        /// <returns>The address, or <see langword="null"/>.</returns>
        private static string ImageOf(string description)
        {
            return ProseText.Images(description).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x) && !x.StartsWith("data:", StringComparison.OrdinalIgnoreCase));
        }
    }
}
