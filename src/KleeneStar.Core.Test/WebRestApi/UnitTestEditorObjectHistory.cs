using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests the views of the add-on <c>ks-history</c> (<see cref="EditorObjectHistory"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestEditorObjectHistory
    {
        private static readonly Guid WorkspaceId = Guid.Parse("ED1A0000-0000-4000-8000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("ED1A0000-0000-4000-8000-000000000002");
        private static readonly Guid AdaId = Guid.Parse("ED1A0000-0000-4000-8000-000000000003");
        private static readonly Guid BobId = Guid.Parse("ED1A0000-0000-4000-8000-000000000004");
        private static readonly Guid PageId = Guid.Parse("ED1A0000-0000-4000-8000-000000000005");
        private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Tests that the last change is the one asked for when one row is, with its time and
        /// its author.
        /// </summary>
        [Fact]
        public void LastChange()
        {
            var change = Assert.Single(EditorObjectHistory.Changes(Seed(nameof(LastChange)), 1));

            Assert.Equal(new EditorObjectChange(5, Now.AddDays(5), null, CommitType.Archived, null), change);
        }

        /// <summary>
        /// Tests that the table lists the changes last first, no more than asked for, with a
        /// comment only where the author wrote one.
        /// </summary>
        [Fact]
        public void Changes()
        {
            var page = Seed(nameof(Changes));
            var changes = EditorObjectHistory.Changes(page, 50);

            Assert.Equal([5, 4, 3, 2, 1], changes.Select(x => x.Number));
            Assert.Equal([null, "Ada", "Bob", "Ada", "Ada"], changes.Select(x => x.Author));
            Assert.Equal([null, null, "typo", null, null], changes.Select(x => x.Message));
            Assert.Equal([5, 4], EditorObjectHistory.Changes(page, 2).Select(x => x.Number));
            Assert.Single(EditorObjectHistory.Changes(page, 0));
        }

        /// <summary>
        /// Tests that the people come with the number of their changes, the most active first,
        /// and that the system is no person.
        /// </summary>
        [Fact]
        public void Contributors()
        {
            var page = Seed(nameof(Contributors));

            Assert.Equal
            (
                [new EditorObjectContributor("Ada", 3, Now.AddDays(4)), new EditorObjectContributor("Bob", 1, Now.AddDays(3))],
                EditorObjectHistory.Contributors(page, 10)
            );
            Assert.Equal(["Ada"], EditorObjectHistory.Contributors(page, 1).Select(x => x.Name));
        }

        /// <summary>
        /// Tests that no view is answered to a reader who may not read the history, nor for a
        /// page that is not there. A fixture has no policy registry, so any grant refuses
        /// everyone.
        /// </summary>
        [Fact]
        public void Refusals()
        {
            var page = Seed(nameof(Refusals));

            using (CoreHub.SessionManager.BeginIdentity(BobId))
            {
                Assert.True(EditorObjectHistory.MayRead(page));
                Assert.Equal(5, EditorObjectHistory.Changes(page, 50).Count);
            }

            using (var db = CoreHubFixture.CreateDbContext(nameof(Refusals)))
            {
                db.PermissionAssignments.Add(new PermissionAssignment(Guid.NewGuid()) { Scope = PermissionScope.Class, ScopeId = ClassId.ToString(), IdentityId = BobId, Policy = "class_view_policy" });
                db.SaveChanges();
            }

            using var identity = CoreHub.SessionManager.BeginIdentity(BobId);

            Assert.False(EditorObjectHistory.MayRead(page));
            Assert.Null(EditorObjectHistory.Changes(page, 50));
            Assert.Null(EditorObjectHistory.Contributors(page, 50));
            Assert.False(EditorObjectHistory.MayRead(null));
        }

        /// <summary>
        /// Seeds a page with five changes: Ada, Ada, Bob with a comment, Ada, the system.
        /// </summary>
        /// <param name="connection">The name of the in-memory database.</param>
        /// <returns>The page.</returns>
        private static ObjectEntity Seed(string connection)
        {
            CoreHubFixture.Initialize(connection);

            using var db = CoreHubFixture.CreateDbContext(connection);

            db.Identities.Add(new Identity { Id = AdaId, Name = "Ada", UserName = "ada", Email = "ada@example.test", PasswordHash = "x" });
            db.Identities.Add(new Identity { Id = BobId, Name = "Bob", UserName = "bob", Email = "bob@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "H", Name = "History" });
            db.Classes.Add(new Model.Entities.Class { Id = ClassId, Name = "Page", WorkspaceId = WorkspaceId, Kind = ObjectKind.Document });
            db.Objects.Add(new ObjectEntity(PageId) { Key = "H-1", Summary = "Page", Kind = ObjectKind.Document, WorkspaceId = WorkspaceId, ClassId = ClassId });

            var number = 0;

            void Commit(Guid? author, CommitType type, string message = null)
            {
                number++;
                db.Commits.Add(new Commit
                {
                    ObjectId = PageId,
                    ObjectKey = "H-1",
                    Number = number,
                    Type = type,
                    CreatedById = author,
                    CreatedByName = author == AdaId ? "Ada before" : author == BobId ? "Bob" : null,
                    Created = Now.AddDays(number),
                    Message = message
                });
            }

            Commit(AdaId, CommitType.Created);
            Commit(AdaId, CommitType.Updated);
            Commit(BobId, CommitType.Updated, " typo ");
            Commit(AdaId, CommitType.Updated, " ");
            Commit(null, CommitType.Archived);
            db.SaveChanges();

            return CoreHub.ObjectManager.GetObject(PageId);
        }
    }
}
