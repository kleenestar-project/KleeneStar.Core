using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using WebExpress.WebUI.WebEditor;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests what the add-on <c>ks-include</c> is answered (<see cref="EditorInclude"/>): the
    /// content of a page, and why some pages are not shown.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestEditorInclude
    {
        private static readonly Guid WorkspaceId = Guid.Parse("ED190000-0000-4000-8000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("ED190000-0000-4000-8000-000000000002");
        private static readonly Guid ReaderId = Guid.Parse("ED190000-0000-4000-8000-000000000003");

        /// <summary>
        /// Tests that the content of a document and of a blog post is answered as the editor
        /// document it is, whatever the casing of the key.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="text">The text of the content.</param>
        [Theory]
        [InlineData("I-1", "first page")]
        [InlineData(" i-1 ", "first page")]
        [InlineData("I-2", "a blog post")]
        public void Content(string key, string text)
        {
            Seed(nameof(Content));

            var result = EditorInclude.Find(key, "I-9", []);

            Assert.Equal(EditorIncludeState.Shown, result.State);
            Assert.Equal(key.Trim().ToUpperInvariant(), result.Target.Key);
            Assert.Equal(text, EditorState.ToPlainText(result.Document)?.Trim());
        }

        /// <summary>
        /// Tests that a page without content is shown as one, not as a missing one.
        /// </summary>
        [Fact]
        public void EmptyPage()
        {
            Seed(nameof(EmptyPage));

            var result = EditorInclude.Find("I-3", null, []);

            Assert.Equal(EditorIncludeState.Shown, result.State);
            Assert.Null(result.Document);
        }

        /// <summary>
        /// Tests that a page the reader may not see is answered exactly like one that does not
        /// exist, whatever is around it.
        /// </summary>
        [Fact]
        public void HiddenAndUnknownPagesAreMissing()
        {
            Seed(nameof(HiddenAndUnknownPagesAreMissing));

            ObjectEntity hidden;

            using (CoreHub.SecurityLevelManager.BeginUnrestricted())
            {
                hidden = CoreHub.ObjectManager.GetObjectByKey("I-4");
            }

            Assert.NotNull(hidden);

            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
            var missing = new EditorIncludeResult(EditorIncludeState.Missing);

            Assert.Equal(missing, EditorInclude.Find("I-404", null, []));
            Assert.Equal(missing, EditorInclude.Find("", null, []));
            Assert.Equal(missing, EditorInclude.Find(null, null, []));
            Assert.Equal(missing, EditorInclude.Find("I-4", null, []));
            Assert.Equal(missing, EditorInclude.Find("I-4", "I-4", [hidden.Id]));
            Assert.Equal(EditorIncludeState.Shown, EditorInclude.Find("I-1", null, []).State);
        }

        /// <summary>
        /// Tests that a page is not shown within itself: not directly, not through a page it
        /// shows, and whether the page is named by its key or its id.
        /// </summary>
        [Fact]
        public void Circles()
        {
            Seed(nameof(Circles));

            var first = CoreHub.ObjectManager.GetObjectByKey("I-1").Id;
            var second = CoreHub.ObjectManager.GetObjectByKey("I-2").Id;

            Assert.Equal(EditorIncludeState.Circular, EditorInclude.Find("I-1", "i-1", []).State);
            Assert.Equal(EditorIncludeState.Circular, EditorInclude.Find("I-1", first.ToString(), []).State);
            Assert.Equal(EditorIncludeState.Circular, EditorInclude.Find("I-1", first.ToString(), [second]).State);
            Assert.Equal(EditorIncludeState.Circular, EditorInclude.Find("I-1", "I-3", [first, second]).State);
            // the same page twice beside each other is no circle
            Assert.Equal(EditorIncludeState.Shown, EditorInclude.Find("I-1", "I-3", [second]).State);
        }

        /// <summary>
        /// Tests that three pages are shown within each other and no fourth.
        /// </summary>
        [Fact]
        public void Depth()
        {
            Seed(nameof(Depth));

            var around = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToList();

            Assert.Equal(EditorIncludeState.Shown, EditorInclude.Find("I-1", "I-9", [.. around.Take(2)]).State);

            var result = EditorInclude.Find("I-1", "I-9", around);

            Assert.Equal(EditorIncludeState.Depth, result.State);
            Assert.Null(result.Document);
        }

        /// <summary>
        /// Tests that only documents and blog posts are shown, and no workbook.
        /// </summary>
        /// <param name="key">The key.</param>
        [Theory]
        [InlineData("I-5")]
        [InlineData("I-6")]
        public void OtherObjects(string key)
        {
            Seed(nameof(OtherObjects));

            var result = EditorInclude.Find(key, null, []);

            Assert.Equal(EditorIncludeState.Unsupported, result.State);
            Assert.Null(result.Document);
        }

        /// <summary>
        /// Tests that what is no id among the pages around is left out.
        /// </summary>
        [Fact]
        public void ParseAround()
        {
            Assert.Equal([ReaderId, ClassId], EditorInclude.ParseAround($"{ReaderId}, x,,{ClassId},{Guid.Empty}"));
            Assert.Empty(EditorInclude.ParseAround(null));
        }

        /// <summary>
        /// Seeds a page, a blog post, an empty page, a hidden page, an issue and a workbook.
        /// </summary>
        /// <param name="connection">The name of the in-memory database.</param>
        private static void Seed(string connection)
        {
            CoreHubFixture.Initialize(connection);

            using var db = CoreHubFixture.CreateDbContext(connection);

            if (db.Workspaces.Any(x => x.Id == WorkspaceId))
            {
                return;
            }

            // a level that names no group is closed to everyone
            var level = new Model.Entities.SecurityLevel { Id = Guid.NewGuid(), Name = "Secret", ClassId = ClassId };

            void Add(string key, string kind, string description, Guid? levelId = null)
            {
                db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = key, Summary = key, Description = description, Kind = kind, WorkspaceId = WorkspaceId, ClassId = ClassId, SecurityLevelId = levelId });
            }

            db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", UserName = "reader", Email = "reader@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "I", Name = "Include" });
            db.Classes.Add(new Model.Entities.Class { Id = ClassId, Name = "Page", WorkspaceId = WorkspaceId, Kind = ObjectKind.Document });
            db.SecurityLevels.Add(level);

            Add("I-1", ObjectKind.Document, EditorState.FromText("first page"));
            Add("I-2", ObjectKind.Blog, EditorState.FromText("a blog post"));
            Add("I-3", ObjectKind.Document, null);
            Add("I-4", ObjectKind.Document, EditorState.FromText("secret"), level.Id);
            Add("I-5", ObjectKind.Issue, EditorState.FromText("an issue"));
            Add("I-6", ObjectKind.Document, """{"version":1,"sheets":[{"name":"S","rowCount":5,"colCount":4,"cells":{"A1":{"v":"cell"}}}]}""");
            db.SaveChanges();
        }
    }
}
