using KleeneStar.Core.WebDashboard;
using KleeneStar.Core.WebDashboard.Widgets;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests the filters behind the editor's object add-ons (<see cref="EditorObjectQuery"/>):
    /// the columns a filter narrows by, the WQL statement beside them, the "mine" filter for
    /// nobody, and the child pages of a document.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestEditorObjectQuery
    {
        private static readonly Guid WorkspaceId = Guid.Parse("ED170000-0000-4000-8000-000000000001");
        private static readonly Guid IssueClassId = Guid.Parse("ED170000-0000-4000-8000-000000000002");
        private static readonly Guid PageClassId = Guid.Parse("ED170000-0000-4000-8000-000000000003");
        private static readonly Guid ParentId = Guid.Parse("ED170000-0000-4000-8000-000000000010");
        private static readonly Guid ReaderId = Guid.Parse("ED170000-0000-4000-8000-000000000020");

        /// <summary>
        /// Seeds a workspace with three issues and a page with two child pages.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using var db = CoreHubFixture.CreateDbContext(database);

            if (db.Workspaces.Any(x => x.Id == WorkspaceId))
            {
                return;
            }

            var now = DateTime.UtcNow;

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "EDQ", Name = "editor" });
            db.Classes.Add(new Model.Entities.Class { Id = IssueClassId, Name = "Ticket", WorkspaceId = WorkspaceId, Kind = ObjectKind.Issue });
            db.Classes.Add(new Model.Entities.Class { Id = PageClassId, Name = "Page", WorkspaceId = WorkspaceId, Kind = ObjectKind.Document });

            db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = "EDQ-1", Summary = "mail down", Kind = ObjectKind.Issue, WorkspaceId = WorkspaceId, ClassId = IssueClassId, Created = now, Updated = now.AddMinutes(-3) });
            db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = "EDQ-2", Summary = "printer jam", Kind = ObjectKind.Issue, WorkspaceId = WorkspaceId, ClassId = IssueClassId, Created = now, Updated = now.AddMinutes(-2) });
            db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = "EDQ-3", Summary = "mail slow", Kind = ObjectKind.Issue, WorkspaceId = WorkspaceId, ClassId = IssueClassId, Created = now, Updated = now.AddMinutes(-1) });
            db.Objects.Add(new ObjectEntity(ParentId) { Key = "EDQ-10", Summary = "Handbook", Kind = ObjectKind.Document, WorkspaceId = WorkspaceId, ClassId = PageClassId, Created = now, Updated = now });
            db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = "EDQ-12", Summary = "Setup", Kind = ObjectKind.Document, WorkspaceId = WorkspaceId, ClassId = PageClassId, ParentId = ParentId, Created = now, Updated = now });
            db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = "EDQ-11", Summary = "Basics", Kind = ObjectKind.Document, WorkspaceId = WorkspaceId, ClassId = PageClassId, ParentId = ParentId, Created = now, Updated = now });
            db.SaveChanges();
        }

        /// <summary>
        /// Adds pages below the two child pages: Terms below Basics, Linux and Windows below
        /// Setup, and Debian below Linux.
        /// </summary>
        /// <param name="database">The per-test in-memory database name.</param>
        private static void SeedTree(string database)
        {
            using var db = CoreHubFixture.CreateDbContext(database);

            Guid Add(string summary, Guid parentId)
            {
                var page = new ObjectEntity(Guid.NewGuid()) { Key = "EDQ-" + summary, Summary = summary, Kind = ObjectKind.Document, WorkspaceId = WorkspaceId, ClassId = PageClassId, ParentId = parentId };

                db.Objects.Add(page);

                return page.Id;
            }

            var setup = db.Objects.Single(x => x.Key == "EDQ-12").Id;

            Add("Windows", setup);
            Add("Debian", Add("Linux", setup));
            Add("Terms", db.Objects.Single(x => x.Key == "EDQ-11").Id);
            db.SaveChanges();
        }

        /// <summary>
        /// Workspace, class and kind narrow the query; the objects come changed last first,
        /// the total counts all of them and the items stop at the maximum.
        /// </summary>
        [Fact]
        public void ColumnsNarrowAndTheNewestComeFirst()
        {
            Seed(nameof(ColumnsNarrowAndTheNewestComeFirst));

            var result = EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Class: "ticket", Kind: "issue", Max: 2), Guid.Empty);

            Assert.Equal(3, result.Total);
            Assert.False(result.Truncated);
            Assert.Equal(["EDQ-3", "EDQ-2"], result.Items.Select(x => x.Object.Key));
        }

        /// <summary>
        /// "any" and blank mean every kind - not the default kind, which is what
        /// <c>ObjectKind.Normalize</c> would make of blank.
        /// </summary>
        [Fact]
        public void AnyKindMeansEveryKind()
        {
            Seed(nameof(AnyKindMeansEveryKind));

            Assert.Equal(6, EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Kind: "any", Max: 50), Guid.Empty).Total);
            Assert.Equal(6, EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Max: 50), Guid.Empty).Total);
            Assert.Equal(3, EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Kind: "document", Max: 50), Guid.Empty).Total);
        }

        /// <summary>
        /// A WQL statement narrows beside the other settings.
        /// </summary>
        [Fact]
        public void WqlNarrowsTheRows()
        {
            Seed(nameof(WqlNarrowsTheRows));

            var result = EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Wql: "Summary ~ \"mail\"", Max: 50), Guid.Empty);

            Assert.Equal(["EDQ-3", "EDQ-1"], result.Items.Select(x => x.Object.Key));
        }

        /// <summary>
        /// The order of the statement is that of the list, its paging is not: how many objects are
        /// shown and counted is a matter of the add-on. A statement that cannot be read selects
        /// nothing rather than everything.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the objects shown.</param>
        /// <param name="total">The number of objects counted.</param>
        [Theory]
        [InlineData("Kind = \"issue\"", "EDQ-3 EDQ-2", 3)]
        [InlineData("Kind = \"issue\" order by Key", "EDQ-1 EDQ-2", 3)]
        [InlineData("Kind = \"issue\" order by Summary desc take 1", "EDQ-2 EDQ-3", 3)]
        [InlineData("Kind = \"issue\" order by Key skip 2", "EDQ-1 EDQ-2", 3)]
        [InlineData("Key = \"EDQ-3\"", "EDQ-3", 1)]
        [InlineData("Kind =", "", 0)]
        public void OrderCountsAndPagingDoesNot(string wql, string expected, int total)
        {
            Seed(nameof(OrderCountsAndPagingDoesNot));

            var result = EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Wql: wql, Max: 2), Guid.Empty);

            Assert.Equal(expected, string.Join(" ", result.Items.Select(x => x.Object.Key)));
            Assert.Equal(total, result.Total);
            Assert.False(result.Truncated);
        }

        /// <summary>
        /// The posts of a page come by their creation, the last one first, whatever was changed
        /// since and whatever order the statement names.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData(null)]
        [InlineData("Kind = \"issue\" order by Key")]
        public void NewestComeByTheirCreation(string wql)
        {
            var database = nameof(NewestComeByTheirCreation) + wql;

            Seed(database);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Objects.Single(x => x.Key == "EDQ-2").Created = DateTime.UtcNow.AddDays(1);
                db.Objects.Single(x => x.Key == "EDQ-3").Created = DateTime.UtcNow.AddDays(-1);
                db.SaveChanges();
            }

            var result = EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Kind: "issue", Wql: wql, Max: 2, Newest: true), Guid.Empty);

            Assert.Equal(["EDQ-2", "EDQ-1"], result.Items.Select(x => x.Object.Key));
            Assert.Equal(3, result.Total);
        }

        /// <summary>
        /// A workspace or class that does not exist selects nothing rather than everything, and
        /// "assigned to the reader" selects nothing for nobody.
        /// </summary>
        [Fact]
        public void UnknownNamesAndNobodySelectNothing()
        {
            Seed(nameof(UnknownNamesAndNobodySelectNothing));

            Assert.Equal(0, EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "NOPE"), Guid.Empty).Total);
            Assert.Equal(0, EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Class: "Nope"), Guid.Empty).Total);
            Assert.Equal(0, EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Mine: true), Guid.Empty).Total);
        }

        /// <summary>
        /// The child pages of a document are the objects whose parent it is, by summary.
        /// </summary>
        [Fact]
        public void ChildrenAreTheDocumentsBelowBySummary()
        {
            Seed(nameof(ChildrenAreTheDocumentsBelowBySummary));

            var parent = CoreHub.ObjectManager.GetObject(ParentId);

            Assert.Equal(["Basics", "Setup"], EditorObjectQuery.Children(parent, 10).Items.Select(x => x.Object.Summary));
            Assert.All(EditorObjectQuery.Children(parent, 10).Items, x => Assert.Equal(0, x.Depth));
            Assert.Empty(EditorObjectQuery.Children(null, 10).Items);
        }

        /// <summary>
        /// The tree below a page shows as many levels as it is asked for, each page below its
        /// parent and one step deeper.
        /// </summary>
        /// <param name="depth">The number of levels.</param>
        /// <param name="expected">The pages with their depth, in the order of the tree.</param>
        [Theory]
        [InlineData(0, "Basics:0 Setup:0")]
        [InlineData(1, "Basics:0 Setup:0")]
        [InlineData(2, "Basics:0 Terms:1 Setup:0 Linux:1 Windows:1")]
        [InlineData(3, "Basics:0 Terms:1 Setup:0 Linux:1 Debian:2 Windows:1")]
        [InlineData(6, "Basics:0 Terms:1 Setup:0 Linux:1 Debian:2 Windows:1")]
        [InlineData(99, "Basics:0 Terms:1 Setup:0 Linux:1 Debian:2 Windows:1")]
        public void ChildrenOverSeveralLevels(int depth, string expected)
        {
            Seed(nameof(ChildrenOverSeveralLevels) + depth);
            SeedTree(nameof(ChildrenOverSeveralLevels) + depth);

            var tree = EditorObjectQuery.Children(CoreHub.ObjectManager.GetObject(ParentId), 50, depth);

            Assert.Equal(expected, string.Join(" ", tree.Items.Select(x => $"{x.Object.Summary}:{x.Depth}")));
            Assert.False(tree.Truncated);
        }

        /// <summary>
        /// A page the reader may not see is left out with everything beneath it, although the
        /// pages beneath it are not hidden themselves.
        /// </summary>
        [Fact]
        public void AHiddenPageTakesItsSubtreeAlong()
        {
            Seed(nameof(AHiddenPageTakesItsSubtreeAlong));
            SeedTree(nameof(AHiddenPageTakesItsSubtreeAlong));

            using (var db = CoreHubFixture.CreateDbContext(nameof(AHiddenPageTakesItsSubtreeAlong)))
            {
                // a level that names no group is closed to everyone
                var level = new Model.Entities.SecurityLevel { Id = Guid.NewGuid(), Name = "Secret", ClassId = PageClassId };

                db.SecurityLevels.Add(level);
                db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", UserName = "reader", Email = "reader@example.test", PasswordHash = "x" });
                db.Objects.Single(x => x.Summary == "Linux").SecurityLevelId = level.Id;
                db.SaveChanges();
            }

            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
            var tree = EditorObjectQuery.Children(CoreHub.ObjectManager.GetObject(ParentId), 50, 6);

            Assert.Equal(["Basics", "Terms", "Setup", "Windows"], tree.Items.Select(x => x.Object.Summary));
            Assert.Equal(4, tree.Total);
            Assert.False(tree.Truncated);
        }

        /// <summary>
        /// A tree that holds more pages than asked for says so and leaves out the deepest ones.
        /// </summary>
        /// <param name="max">The number of pages.</param>
        /// <param name="expected">The pages.</param>
        /// <param name="truncated">Whether pages were left out.</param>
        [Theory]
        [InlineData(1, "Basics", true)]
        [InlineData(2, "Basics Setup", true)]
        [InlineData(4, "Basics Terms Setup Linux", true)]
        [InlineData(5, "Basics Terms Setup Linux Windows", true)]
        [InlineData(6, "Basics Terms Setup Linux Debian Windows", false)]
        public void ALargeTreeIsCutOff(int max, string expected, bool truncated)
        {
            Seed(nameof(ALargeTreeIsCutOff) + max);
            SeedTree(nameof(ALargeTreeIsCutOff) + max);

            var tree = EditorObjectQuery.Children(CoreHub.ObjectManager.GetObject(ParentId), max, 6);

            Assert.Equal(expected, string.Join(" ", tree.Items.Select(x => x.Object.Summary)));
            Assert.Equal(truncated, tree.Truncated);
        }

        /// <summary>
        /// Pages that name each other as their parent do not keep the tree from ending.
        /// </summary>
        [Fact]
        public void ACircleOfParentsEnds()
        {
            Seed(nameof(ACircleOfParentsEnds));

            using (var db = CoreHubFixture.CreateDbContext(nameof(ACircleOfParentsEnds)))
            {
                db.Objects.Single(x => x.Id == ParentId).ParentId = db.Objects.Single(x => x.Summary == "Setup").Id;
                db.SaveChanges();
            }

            Assert.Equal(["Basics", "Setup"], EditorObjectQuery.Children(CoreHub.ObjectManager.GetObject(ParentId), 50, 6).Items.Select(x => x.Object.Summary));
        }

        /// <summary>
        /// The hierarchy puts a child below its parent; a parent the filter left out is shown
        /// for the branch and not counted. Without it the list stays as it was.
        /// </summary>
        [Fact]
        public void TheHierarchyIsThatOfTheWidget()
        {
            const string wql = "Summary ~ \"mail\"";

            Seed(nameof(TheHierarchyIsThatOfTheWidget));

            using (var db = CoreHubFixture.CreateDbContext(nameof(TheHierarchyIsThatOfTheWidget)))
            {
                db.Objects.Single(x => x.Key == "EDQ-1").ParentId = db.Objects.Single(x => x.Key == "EDQ-2").Id;
                db.SaveChanges();
            }

            var flat = EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Kind: "issue", Wql: wql, Max: 50), Guid.Empty);
            var tree = EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Kind: "issue", Wql: wql, Max: 50, Hierarchy: true), Guid.Empty);

            Assert.Equal(["EDQ-3", "EDQ-1"], flat.Items.Select(x => x.Object.Key));
            Assert.All(flat.Items, x => Assert.True(x.Depth == 0 && !x.Context));
            Assert.Equal(["EDQ-3", "EDQ-2", "EDQ-1"], tree.Items.Select(x => x.Object.Key));
            Assert.Equal([0, 0, 1], tree.Items.Select(x => x.Depth));
            Assert.Equal([false, true, false], tree.Items.Select(x => x.Context));
            Assert.Equal(2, tree.Total);
        }

        /// <summary>
        /// The list and the dashboard widget show the same objects in the same order and count
        /// the same, whatever the filter and its order say.
        /// </summary>
        /// <param name="wql">The filter.</param>
        /// <param name="max">The number of entries.</param>
        [Theory]
        [InlineData("", 50)]
        [InlineData("", 2)]
        [InlineData("Summary ~ \"mail\"", 50)]
        [InlineData("Summary ~ \"mail\"", 1)]
        [InlineData("Summary ~ \"mail\" order by Key desc", 50)]
        [InlineData("order by Key", 50)]
        [InlineData("order by Summary desc", 3)]
        [InlineData("~ \"printer\"", 50)]
        [InlineData("Key = \"NONE-1\"", 50)]
        public void ListAndWidgetAgree(string wql, int max)
        {
            var database = nameof(ListAndWidgetAgree) + wql + max;

            Seed(database);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Objects.Single(x => x.Key == "EDQ-1").ParentId = db.Objects.Single(x => x.Key == "EDQ-2").Id;
                db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = "EDQ-4", Summary = "mail relay", Kind = ObjectKind.Issue, WorkspaceId = WorkspaceId, ClassId = IssueClassId, ParentId = db.Objects.Single(x => x.Key == "EDQ-1").Id, Updated = DateTime.UtcNow.AddMinutes(-9) });
                db.SaveChanges();
            }

            var list = EditorObjectQuery.Run(new EditorObjectFilter(Workspace: "EDQ", Kind: "issue", Wql: wql, Max: max, Hierarchy: true), Guid.Empty);
            var widget = new ObjectListWidget().Load(new DashboardWidgetContext
            {
                Workspaces = [CoreHub.WorkspaceManager.GetWorkspace(WorkspaceId)],
                Kind = ObjectKind.Issue,
                Link = x => "/" + x.Key,
                Settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["wql"] = wql, ["hierarchy"] = "true", ["limit"] = max.ToString() }
            });

            Assert.Null(widget.Error);
            Assert.Equal((widget.Items ?? []).Select(x => (x.Uri, x.Depth, x.Context)), list.Items.Select(x => ("/" + x.Object.Key, x.Depth, x.Context)));
            Assert.Equal(widget.Paging?.Total ?? widget.Items?.Count(x => !x.Context) ?? 0, list.Total);
        }

        /// <summary>
        /// A condition that does not parse is refused with the parser's reason.
        /// </summary>
        [Fact]
        public void AnInvalidConditionIsRefused()
        {
            Assert.True(EditorObjectQuery.TryValidate(null, out _));
            Assert.True(EditorObjectQuery.TryValidate("order by Key", out _));
            Assert.False(EditorObjectQuery.TryValidate("Summary ~~~", out var error));
            Assert.False(string.IsNullOrWhiteSpace(error));
        }
    }
}
