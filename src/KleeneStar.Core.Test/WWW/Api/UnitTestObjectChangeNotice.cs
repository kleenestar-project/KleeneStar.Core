using KleeneStar.Core.WebFragment.Object;
using KleeneStar.Core.WebInclude;
using KleeneStar.Model.Entities;
using System.Reflection;
using System.Text;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebInclude;
using WebExpress.WebCore.WebMessage;
using ChangesEndpoint = global::KleeneStar.Core.WWW.Api._1_.Objects.Changes;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WWW.Api
{
    /// <summary>
    /// Tests the notice an open object page shows when another person changed the object: the
    /// page names its revision, the endpoint answers who committed after it, and the script
    /// hands the answer to WebExpress's popup notifications.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestObjectChangeNotice
    {
        private static readonly Guid WorkspaceId = Guid.Parse("6A1F2D30-8C4B-4E19-9F73-2B5C7D8E0C01");
        private static readonly Guid ClassId = Guid.Parse("7B2E3C41-9D5A-4F2A-8E64-3C6D8E9F0C02");
        private static readonly Guid ObjectId = Guid.Parse("8C3D4B52-AE6B-4A3B-9D55-4D7E9F0A0C03");
        private static readonly Guid ReaderId = Guid.Parse("BF6A7A85-D19E-4D6E-8028-70A12C3D0C04");
        private static readonly Guid OtherId = Guid.Parse("BF6A7A85-D19E-4D6E-8028-70A12C3D0C05");
        private static readonly Guid ThirdId = Guid.Parse("BF6A7A85-D19E-4D6E-8028-70A12C3D0C06");

        /// <summary>
        /// Points the hubs at an isolated database carrying one object without history and the
        /// people who change it.
        /// </summary>
        /// <param name="database">The isolated database name.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "ws-cn", Name = "workspace" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Incident", WorkspaceId = WorkspaceId });
            db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", Email = "reader@kleenestar.test", PasswordHash = "$test$" });
            db.Identities.Add(new Identity { Id = OtherId, Name = "Other", Email = "other@kleenestar.test", PasswordHash = "$test$" });
            db.Objects.Add(new ObjectEntity
            {
                Id = ObjectId,
                Key = "INC-00900",
                Summary = "Printer on fire",
                WorkspaceId = WorkspaceId,
                ClassId = ClassId,
                CreatorId = ReaderId,
                Created = DateTime.UtcNow,
                Updated = DateTime.UtcNow
            });

            db.SaveChanges();
        }

        /// <summary>
        /// Builds a commit of an author at a revision.
        /// </summary>
        /// <param name="number">The revision.</param>
        /// <param name="author">The author, or null for the system.</param>
        /// <returns>The commit.</returns>
        private static Commit Commit(int number, Guid? author)
        {
            return new Commit(Guid.NewGuid()) { ObjectId = ObjectId, Number = number, CreatedById = author };
        }

        /// <summary>
        /// Reads the embedded script the include names.
        /// </summary>
        /// <returns>The script.</returns>
        private static string Script()
        {
            var assembly = typeof(IncludeObjectChangeNoticeScript).Assembly;
            var name = assembly.GetManifestResourceNames()
                .FirstOrDefault(x => x.Replace('\\', '/').EndsWith("js/kleenestar.core.object.changes.js", StringComparison.OrdinalIgnoreCase));

            Assert.NotNull(name);

            using var stream = assembly.GetManifestResourceStream(name!);
            using var reader = new StreamReader(stream!, Encoding.UTF8);

            return reader.ReadToEnd();
        }

        /// <summary>
        /// The reader is told about everybody else, one notice per person carrying that person's
        /// newest commit; the reader's own commits are left out, and the system counts as one.
        /// </summary>
        [Fact]
        public void LatestOfOthers_OnePerOtherAuthor_WithoutTheReader()
        {
            var commits = new[]
            {
                Commit(5, OtherId),
                Commit(6, ReaderId),
                Commit(7, null),
                Commit(8, ThirdId),
                Commit(9, OtherId),
                Commit(10, null),
                Commit(11, ReaderId)
            };

            var picked = ChangesEndpoint.LatestOfOthers(commits, ReaderId);

            Assert.Equal([8, 9, 10], picked.Select(x => x.Number));
            Assert.Equal<Guid?>([ThirdId, OtherId, null], picked.Select(x => x.CreatedById));
        }

        /// <summary>
        /// Nobody signed in has no commits of their own, so every author is reported; the reader
        /// alone, or nothing, reports nothing.
        /// </summary>
        [Fact]
        public void LatestOfOthers_Anonymous_ReportsEverybody_OwnChangesNothing()
        {
            Assert.Equal(2, ChangesEndpoint.LatestOfOthers([Commit(1, ReaderId), Commit(2, OtherId)], Guid.Empty).Count);
            Assert.Empty(ChangesEndpoint.LatestOfOthers([Commit(1, ReaderId), Commit(2, ReaderId)], ReaderId));
            Assert.Empty(ChangesEndpoint.LatestOfOthers(null, ReaderId));
        }

        /// <summary>
        /// A question that names no object is refused.
        /// </summary>
        [Fact]
        public void Retrieve_WithoutObject_IsBadRequest()
        {
            Seed(nameof(Retrieve_WithoutObject_IsBadRequest));

            Assert.IsType<ResponseBadRequest>(new ChangesEndpoint().Retrieve(null));
        }

        /// <summary>
        /// The revision a page is rendered at is the number of the head of the chain, and the
        /// commits after a revision come oldest first with their authors resolved.
        /// </summary>
        [Fact]
        public void CommitManager_HeadNumber_AndCommitsAfter()
        {
            Seed(nameof(CommitManager_HeadNumber_AndCommitsAfter));

            Assert.Equal(0, CoreHub.CommitManager.GetHeadNumber(ObjectId));

            CoreHub.CommitManager.AddCommit(ObjectId, CommitType.Updated, [], ReaderId);
            CoreHub.CommitManager.AddCommit(ObjectId, CommitType.Updated, [], OtherId);
            CoreHub.CommitManager.AddCommit(ObjectId, CommitType.Updated, [], OtherId);

            Assert.Equal(3, CoreHub.CommitManager.GetHeadNumber(ObjectId));

            var after = CoreHub.CommitManager.GetCommitsAfter(ObjectId, 1, 10).ToList();

            Assert.Equal([2, 3], after.Select(x => x.Number));
            Assert.All(after, x => Assert.Equal("Other", x.CreatedBy?.Name));

            // a long absence is told about the newest commits
            Assert.Equal([3], CoreHub.CommitManager.GetCommitsAfter(ObjectId, 0, 1).Select(x => x.Number));
            Assert.Empty(CoreHub.CommitManager.GetCommitsAfter(ObjectId, 3, 10));

            var picked = ChangesEndpoint.LatestOfOthers(CoreHub.CommitManager.GetCommitsAfter(ObjectId, 0, 10), ReaderId);

            Assert.Equal(3, Assert.Single(picked).Number);
        }

        /// <summary>
        /// The include is a discoverable, unscoped plugin include, and the script reads the tags
        /// the fragment writes and hands the notices to WebExpress's popup notification control.
        /// </summary>
        [Fact]
        public void Include_AndScript_AgreeWithTheFragment()
        {
            var type = typeof(IncludeObjectChangeNoticeScript);

            Assert.True(type.IsSealed && type.IsPublic);
            Assert.True(typeof(IInclude).IsAssignableFrom(type));
            Assert.NotNull(type.GetCustomAttribute<AssetAttribute>());
            Assert.DoesNotContain(type.GetCustomAttributes(), x => x.GetType().IsGenericType && x.GetType().GetGenericTypeDefinition() == typeof(ScopeAttribute<>));

            var script = Script();

            Assert.Contains($"\"{ObjectRefreshFragment.MetaName}\"", script);
            Assert.Contains($"\"{ObjectRefreshFragment.DomainMetaName}\"", script);
            Assert.Contains($"\"{ObjectRefreshFragment.RevisionMetaName}\"", script);
            Assert.Contains($"\"{ObjectRefreshFragment.ChangesMetaName}\"", script);
            Assert.Contains("\"webexpress.webapp.popup.show\"", script);
            Assert.Contains("dispatchLocal", script);
        }
    }
}
