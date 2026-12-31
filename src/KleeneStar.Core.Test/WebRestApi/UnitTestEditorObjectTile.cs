using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests what a tile of the editor's add-ons shows of an object
    /// (<see cref="EditorObjectTile"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestEditorObjectTile
    {
        /// <summary>
        /// Writes a document of a paragraph and pictures.
        /// </summary>
        /// <param name="text">The text of the paragraph.</param>
        /// <param name="images">The addresses of the pictures.</param>
        /// <returns>The document as it is stored.</returns>
        private static string Document(string text, params string[] images)
        {
            return new ProseDocument().Paragraph([ProseDocument.Text(text), .. images.Select(x => ProseDocument.Image(x, "Picture"))]).ToString();
        }

        /// <summary>
        /// A tile shows the opening of the description, its first picture that has an address,
        /// and the creator.
        /// </summary>
        [Fact]
        public void TextPictureAndCreator()
        {
            const string Database = nameof(TextPictureAndCreator);
            var creator = Guid.NewGuid();

            CoreHubFixture.Initialize(Database);

            using (var db = CoreHubFixture.CreateDbContext(Database))
            {
                db.Identities.Add(new Identity { Id = creator, Name = "Ada", UserName = "ada", Email = "ada@example.test", PasswordHash = "x" });
                db.SaveChanges();
            }

            var tile = EditorObjectTile.Of(new ObjectEntity(Guid.NewGuid())
            {
                Description = Document("It begins.", "data:image/png;base64,AAAA", "/first.png", "/second.png"),
                // the database answers a moment without its kind
                Created = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Unspecified),
                CreatorId = creator
            });

            Assert.StartsWith("It begins.", tile.Text);
            Assert.Equal("/first.png", tile.Image);
            Assert.Equal("2026-01-02T03:04:05.0000000Z", tile.Created);
            Assert.Equal("Ada", tile.Creator);
        }

        /// <summary>
        /// A long description is cut, and a tile without words, picture or creator has none: the
        /// cells of a spreadsheet are no sentence.
        /// </summary>
        [Fact]
        public void NothingToShow()
        {
            CoreHubFixture.Initialize(nameof(NothingToShow));

            Assert.InRange(Of(Document(string.Join(" ", Enumerable.Repeat("word", 200)))).Text.Length, 100, 190);

            foreach (var description in new[] { null, "", Document(""), """{"version":1,"sheets":[{"name":"A","rowCount":10,"colCount":4,"cells":{"A1":{"v":"Rent"}}}]}""" })
            {
                var tile = Of(description);

                Assert.Null(tile.Text);
                Assert.Null(tile.Image);
                Assert.Null(tile.Creator);
            }

            static EditorObjectTile Of(string description)
            {
                return EditorObjectTile.Of(new ObjectEntity(Guid.NewGuid()) { Description = description });
            }
        }
    }
}
