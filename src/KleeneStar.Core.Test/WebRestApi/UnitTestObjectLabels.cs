using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests the labels of a workspace (<see cref="ObjectLabels"/>) and the condition that finds
    /// the objects carrying one (<see cref="WqlLabel"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestObjectLabels
    {
        private static readonly Guid WorkspaceId = Guid.Parse("ED1B0000-0000-4000-8000-000000000001");
        private static readonly Guid OtherId = Guid.Parse("ED1B0000-0000-4000-8000-000000000002");
        private static readonly Guid ClassId = Guid.Parse("ED1B0000-0000-4000-8000-000000000003");
        private static readonly Guid ReaderId = Guid.Parse("ED1B0000-0000-4000-8000-000000000004");
        private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Tests both orders and the numbers: only the workspace asked for counts, an object
        /// counts once, and archived objects do not.
        /// </summary>
        [Fact]
        public void Orders()
        {
            Seed(nameof(Orders));
            using var unrestricted = CoreHub.SecurityLevelManager.BeginUnrestricted();

            Assert.Equal(["alpha:2", "network:2", "secret:1", "zebra:1"], ObjectLabels.Read(WorkspaceId).Select(x => $"{x.Name}:{x.Count}"));
            Assert.Equal(["secret", "alpha", "zebra", "network"], ObjectLabels.Read(WorkspaceId, recent: true).Select(x => x.Name));
            Assert.Equal(["elsewhere", "network"], ObjectLabels.Read(OtherId).Select(x => x.Name));
            Assert.Equal(3, ObjectLabels.Read(null, "NET").Single().Count);
            Assert.Empty(ObjectLabels.Read(Guid.NewGuid()));
        }

        /// <summary>
        /// Tests that spellings that differ in case are one label. The entity stores them in
        /// lower case, but rows written past it may not be.
        /// </summary>
        [Fact]
        public void Casing()
        {
            Seed(nameof(Casing));

            var network = ObjectLabels.Read(WorkspaceId).Single(x => x.Name == "network");

            Assert.Equal(2, network.Count);
            Assert.Equal(["L-1", "L-2", "X-1"], Find("hasLabel(\"NetWork\") order by Key"));
        }

        /// <summary>
        /// Tests that a label that is on hidden objects alone does not show, and that the number
        /// and the time of another one do not tell that a hidden object carries it.
        /// </summary>
        [Fact]
        public void HiddenObjects()
        {
            Seed(nameof(HiddenObjects));
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);

            Assert.Equal(["alpha:1", "network:2", "zebra:1"], ObjectLabels.Read(WorkspaceId).Select(x => $"{x.Name}:{x.Count}"));
            Assert.Equal(["zebra", "network", "alpha"], ObjectLabels.Read(WorkspaceId, recent: true).Select(x => x.Name));
            Assert.Equal(["zebra"], WqlLabel.Suggest("Z"));
            Assert.Empty(WqlLabel.Suggest("sec"));
            Assert.Empty(Find("hasLabel(\"secret\")"));
        }

        /// <summary>
        /// Tests the condition alone, with several labels and beside others.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the matches.</param>
        [Theory]
        [InlineData("hasLabel(\"zebra\")", "L-2")]
        [InlineData("hasLabel(\"zebra\", \"elsewhere\") order by Key", "L-2 X-1")]
        [InlineData("hasLabel(\"network\") and Workspace.Key = \"L\" order by Key", "L-1 L-2")]
        [InlineData("hasLabel(\"nothing\")", "")]
        public void Condition(string wql, string expected)
        {
            Seed(nameof(Condition));

            Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), Find(wql));
        }

        /// <summary>
        /// Tests that the search a label leads to finds what was counted, also for a label with
        /// quotes.
        /// </summary>
        [Fact]
        public void SearchFindsWhatIsCounted()
        {
            Seed(nameof(SearchFindsWhatIsCounted));
            using var unrestricted = CoreHub.SecurityLevelManager.BeginUnrestricted();

            using (var db = CoreHubFixture.CreateDbContext(nameof(SearchFindsWhatIsCounted)))
            {
                db.ObjectTags.Add(new ObjectTag { ObjectId = db.Objects.Single(x => x.Key == "L-1").Id, Name = "19\" rack \\ new", Created = Now });
                db.SaveChanges();
            }

            Assert.All(ObjectLabels.Read(WorkspaceId), x => Assert.Equal(x.Count, Find(WqlLabel.Condition(x.Name, "L")).Count));
        }

        /// <summary>
        /// Tests the labels of the objects a filter selects, and that the search each leads to finds
        /// what was counted: it carries the filter, without the order and the paging.
        /// </summary>
        /// <param name="wql">The filter.</param>
        /// <param name="expected">The labels with their numbers.</param>
        [Theory]
        [InlineData("Workspace.Key = \"X\"", "elsewhere:1 network:1")]
        [InlineData("Workspace.Key = \"L\" and not Key = \"L-1\"", "network:1 zebra:1")]
        [InlineData("Key = \"L-1\" or Key = \"X-1\" order by Key take 1", "alpha:1 elsewhere:1 network:2")]
        [InlineData("isOpen() and Summary in (\"L-2\", 'X-1') skip 5", "elsewhere:1 network:2 zebra:1")]
        [InlineData("hasLabel(\"zebra\")", "network:1 zebra:1")]
        [InlineData("order by Key", "alpha:1 elsewhere:1 network:3 zebra:1")]
        [InlineData("Key = \"NONE-1\"", "")]
        public void Selection(string wql, string expected)
        {
            Seed(nameof(Selection));
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);

            var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);
            var labels = ObjectLabels.Read(null, selection: EditorObjectQuery.Unpaged(statement.ToQuery(WqlQueryMode.Translatable)));

            Assert.Equal(expected, string.Join(" ", labels.Select(x => $"{x.Name}:{x.Count}")));
            Assert.All(labels, x => Assert.Equal(x.Count, Find(WqlLabel.Condition(x.Name, statement)).Count));
        }

        /// <summary>
        /// Tests that the address of the search carries the whole condition, whatever the label holds.
        /// </summary>
        /// <param name="label">The label.</param>
        [Theory]
        [InlineData("r&d")]
        [InlineData("c# + .net")]
        [InlineData("100 % \"ü\"")]
        public void SearchAddress(string label)
        {
            var condition = WqlLabel.Condition(label, "L");
            var query = global::KleeneStar.Core.WebFragment.Search.SavedSearchRun.WqlQuery(condition).ToString();

            Assert.DoesNotContain(query, x => x is '&' or '#' or '+' or ' ' or '"');
            Assert.Equal("wql=" + condition, Uri.UnescapeDataString(query));
        }

        /// <summary>
        /// Tests that a call without a label is refused.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("hasLabel()")]
        [InlineData("hasLabel(\"\")")]
        [InlineData("hasLabel(12)")]
        public void Refusals(string wql)
        {
            Seed(nameof(Refusals));

            Assert.True(WqlWithin.CreateParser<ObjectEntity>().Parse(wql).HasErrors);
        }

        /// <summary>
        /// Runs a statement and returns the keys of its matches.
        /// </summary>
        private static List<string> Find(string wql)
        {
            var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);

            Assert.False(statement.HasErrors, statement.Error?.Message);

            // the search page lists the active objects
            return [.. CoreHub.ObjectManager.GetObjects(statement.ToQuery(WqlQueryMode.Translatable)).Where(x => x.State == WorkspaceState.Active).Select(x => x.Key)];
        }

        /// <summary>
        /// Seeds labeled objects of two workspaces, one of them hidden and one archived.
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
            var day = 0;

            void Add(string key, Guid workspaceId, string labels, Guid? levelId = null, WorkspaceState state = WorkspaceState.Active)
            {
                var id = Guid.NewGuid();

                db.Objects.Add(new ObjectEntity(id) { Key = key, Summary = key, WorkspaceId = workspaceId, ClassId = ClassId, SecurityLevelId = levelId, State = state });

                foreach (var label in labels.Split(' '))
                {
                    var tag = new ObjectTag { ObjectId = id, Name = label, Created = Now.AddDays(day++) };

                    db.ObjectTags.Add(tag);
                }
            }

            db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", UserName = "reader", Email = "reader@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "L", Name = "Labels" });
            db.Workspaces.Add(new Workspace { Id = OtherId, Key = "X", Name = "Other" });
            db.Classes.Add(new Model.Entities.Class { Id = ClassId, Name = "Page", WorkspaceId = WorkspaceId });
            db.SecurityLevels.Add(level);

            Add("L-1", WorkspaceId, "alpha Network");
            Add("L-2", WorkspaceId, "NETWORK zebra");
            Add("L-3", WorkspaceId, "alpha secret", level.Id);
            Add("L-4", WorkspaceId, "zebra archive", state: WorkspaceState.Archived);
            Add("X-1", OtherId, "network elsewhere");
            db.SaveChanges();
        }
    }
}
