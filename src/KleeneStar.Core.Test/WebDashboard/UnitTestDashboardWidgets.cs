using KleeneStar.Core.WebDashboard;
using KleeneStar.Core.WebDashboard.Widgets;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebDashboard
{
    /// <summary>
    /// Tests the dashboard widgets the core ships (<see cref="IDashboardWidget"/>): they keep to
    /// the board's workspace and kind, leave archived objects out, narrow by WQL and answer a
    /// filter that does not parse with its reason instead of failing.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestDashboardWidgets
    {
        private static readonly Guid WorkspaceId = Guid.Parse("DB000000-0000-0000-0000-000000000001");
        private static readonly Guid OtherWorkspaceId = Guid.Parse("DB000000-0000-0000-0000-000000000002");
        private static readonly Guid BugClassId = Guid.Parse("DB000000-0000-0000-0000-000000000003");
        private static readonly Guid TaskClassId = Guid.Parse("DB000000-0000-0000-0000-000000000004");
        private static readonly Guid AssetClassId = Guid.Parse("DB000000-0000-0000-0000-000000000005");
        private static readonly Guid BlogClassId = Guid.Parse("DB000000-0000-0000-0000-000000000006");
        private static readonly Guid AssigneeId = Guid.Parse("DB000000-0000-0000-0000-000000000007");

        /// <summary>
        /// Seeds a workspace with three active issues - two about mail, one about a printer -
        /// an archived issue about mail, an asset about mail and two blog posts, plus a second
        /// workspace with an issue about mail that no board of the first shows.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        /// <returns>The workspace the boards stand for.</returns>
        private static Workspace Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            var workspace = new Workspace { Id = WorkspaceId, Key = "DW", Name = "Dashboard", State = WorkspaceState.Active };

            db.Workspaces.AddRange(workspace, new Workspace { Id = OtherWorkspaceId, Key = "DX", Name = "Other", State = WorkspaceState.Active });
            db.Classes.AddRange
            (
                new Class { Id = BugClassId, Name = "Bug", WorkspaceId = WorkspaceId, State = ClassState.Active, Kind = ObjectKind.Issue },
                new Class { Id = TaskClassId, Name = "Task", WorkspaceId = WorkspaceId, State = ClassState.Active, Kind = ObjectKind.Issue },
                new Class { Id = AssetClassId, Name = "Device", WorkspaceId = WorkspaceId, State = ClassState.Active, Kind = ObjectKind.Asset },
                new Class { Id = BlogClassId, Name = "Post", WorkspaceId = WorkspaceId, State = ClassState.Active, Kind = ObjectKind.Blog }
            );

            var now = DateTime.UtcNow;

            db.Objects.AddRange
            (
                Make("DW-1", "Outlook not receiving mail", BugClassId, ObjectKind.Issue, now.AddHours(-1), assignee: AssigneeId),
                Make("DW-2", "Printer prints stripes", BugClassId, ObjectKind.Issue, now.AddHours(-2)),
                Make("DW-3", "Migrate mail archive", TaskClassId, ObjectKind.Issue, now.AddHours(-3)),
                Make("DW-4", "Old mail relay", BugClassId, ObjectKind.Issue, now, WorkspaceState.Archived),
                Make("DW-5", "Mail server", AssetClassId, ObjectKind.Asset, now),
                Make("DW-6", "Welcome to the team", BlogClassId, ObjectKind.Blog, now.AddDays(-2),
                    description: "{\"version\":1,\"doc\":{\"type\":\"doc\",\"children\":[{\"type\":\"p\",\"children\":[{\"type\":\"text\",\"text\":\"We start on Monday.\"}]}]}}"),
                Make("DW-7", "Release 2.0 is out", BlogClassId, ObjectKind.Blog, now.AddDays(-1)),
                Make("DX-1", "Mail in the other workspace", BugClassId, ObjectKind.Issue, now, workspaceId: OtherWorkspaceId)
            );

            db.SaveChanges();

            return workspace;
        }

        /// <summary>
        /// Builds an object.
        /// </summary>
        private static ObjectEntity Make(string key, string summary, Guid classId, string kind, DateTime created,
            WorkspaceState state = WorkspaceState.Active, Guid? assignee = null, string description = null, Guid? workspaceId = null)
        {
            return new ObjectEntity(Guid.NewGuid())
            {
                Key = key,
                Summary = summary,
                Description = description,
                WorkspaceId = workspaceId ?? WorkspaceId,
                ClassId = classId,
                Kind = kind,
                State = state,
                AssigneeId = assignee,
                Created = created,
                Updated = created
            };
        }

        /// <summary>
        /// Builds the context of the issue board of the workspace.
        /// </summary>
        private static DashboardWidgetContext Board(Workspace workspace, Dictionary<string, string> settings, string kind = ObjectKind.Issue, Guid? identityId = null)
        {
            return new DashboardWidgetContext
            {
                Workspaces = [workspace],
                Kind = kind,
                IdentityId = identityId ?? Guid.Empty,
                // a fixture has no sitemap to build page addresses from
                Link = x => "/" + x.Key,
                Settings = new Dictionary<string, string>(settings, StringComparer.OrdinalIgnoreCase)
            };
        }

        /// <summary>
        /// The list keeps to the workspace and the kind of the board, leaves archived objects out,
        /// narrows by the filter and puts the objects changed last first.
        /// </summary>
        [Fact]
        public void ObjectList_NarrowsByWqlWithinTheBoard()
        {
            // arrange
            var workspace = Seed(nameof(ObjectList_NarrowsByWqlWithinTheBoard));

            // act
            var data = new ObjectListWidget().Load(Board(workspace, new() { ["wql"] = "Summary ~ \"mail\"" }));

            // validation
            Assert.Null(data.Error);
            Assert.Equal(DashboardWidgetData.ListShape, data.Shape);
            Assert.Equal(["DW-1", "DW-3"], data.Items.Select(x => x.Meta));
            Assert.Equal("/DW-1", data.Items[0].Uri);
            Assert.Null(data.Paging);
        }

        /// <summary>
        /// Combines the dashboard search and personal scope with the widget's stored query before paging.
        /// </summary>
        /// <param name="search">The plain search term.</param>
        /// <param name="wql">The advanced search expression.</param>
        /// <param name="offset">The position requested by the pager.</param>
        /// <param name="mine">Whether to show objects assigned to the caller.</param>
        [Theory]
        [InlineData("mail", null, 0, true)]
        [InlineData("outlook", null, 1, false)]
        [InlineData(null, "Summary ~ \"outlook\"", 10, false)]
        public void ObjectList_CombinesDashboardQueryWithWidgetFilter(string search, string wql, int offset, bool mine)
        {
            // arrange
            var workspace = Seed(nameof(ObjectList_CombinesDashboardQueryWithWidgetFilter) + offset);
            var board = Board(workspace, new() { ["wql"] = "Summary ~ \"mail\"", ["limit"] = "1" });
            using var identity = CoreHub.SessionManager.BeginIdentity(AssigneeId);

            // act
            var data = new ObjectListWidget().Load(board.WithQuery(offset, search, wql,
                mine ? ["qf_mine", "qf_archived"] : []));

            // validation
            Assert.Null(data.Error);
            Assert.Equal("DW-1", Assert.Single(data.Items).Meta);
            Assert.Null(data.Paging);
        }

        /// <summary>
        /// An advanced search that does not parse is answered with the translated reason the
        /// widget filter gets, not with the text of an exception.
        /// </summary>
        [Fact]
        public void DashboardSearch_InvalidWqlIsAnsweredLikeTheWidgetFilter()
        {
            // arrange
            var workspace = Seed(nameof(DashboardSearch_InvalidWqlIsAnsweredLikeTheWidgetFilter));
            var widget = new ObjectListWidget().Load(Board(workspace, new() { ["wql"] = "Summary ~ ~ (" }));

            // act
            var search = new ObjectListWidget().Load(Board(workspace, []).WithQuery(0, null, "Summary ~ ~ (", []));

            // validation
            Assert.Null(search.Items);
            Assert.Equal(widget.Error, search.Error);
            Assert.DoesNotContain("cannot be executed", search.Error);
        }

        /// <summary>
        /// The news widget reads another kind than the board: the search narrows its posts, the
        /// chips of the board do not.
        /// </summary>
        [Fact]
        public void News_TakesTheSearchButNotTheChipsOfTheBoard()
        {
            // arrange
            var workspace = Seed(nameof(News_TakesTheSearchButNotTheChipsOfTheBoard));
            var board = Board(workspace, []);
            using var identity = CoreHub.SessionManager.BeginIdentity(AssigneeId);

            // act
            var chips = new NewsWidget().Load(board.WithQuery(0, null, null, ["qf_mine"]));
            var search = new NewsWidget().Load(board.WithQuery(0, "release", null, ["qf_mine"]));

            // validation
            Assert.Equal(2, chips.Items.Count);
            Assert.Equal("Release 2.0 is out", Assert.Single(search.Items).Title);
        }

        /// <summary>
        /// A list longer than its limit is paged: the page asked for is shown with the range it
        /// covers, and a page past the end is moved back to the last one.
        /// </summary>
        /// <param name="offset">The offset the pager asks for.</param>
        /// <param name="shown">The key of the object shown on the page.</param>
        /// <param name="start">The offset of the page shown.</param>
        [Theory]
        [InlineData(0, "DW-1", 0)]
        [InlineData(1, "DW-2", 1)]
        [InlineData(2, "DW-3", 2)]
        [InlineData(99, "DW-3", 2)]
        public void ObjectList_PagesPastItsLimit(int offset, string shown, int start)
        {
            // arrange
            var workspace = Seed(nameof(ObjectList_PagesPastItsLimit) + offset);

            // act
            var data = new ObjectListWidget().Load(Board(workspace, new() { ["limit"] = "1" }).WithOffset(offset));

            // validation
            Assert.Equal(shown, Assert.Single(data.Items).Meta);
            Assert.NotNull(data.Paging);
            Assert.Equal(start, data.Paging.Offset);
            Assert.Equal(1, data.Paging.Limit);
            Assert.Equal(3, data.Paging.Total);
        }

        /// <summary>
        /// A list that fits on one page has no pager.
        /// </summary>
        [Fact]
        public void ObjectList_OnOnePageHasNoPager()
        {
            // arrange
            var workspace = Seed(nameof(ObjectList_OnOnePageHasNoPager));

            // act
            var data = new ObjectListWidget().Load(Board(workspace, []).WithOffset(10));

            // validation
            Assert.Equal(3, data.Items.Count);
            Assert.Null(data.Paging);
        }

        /// <summary>
        /// A filter that does not parse is answered with its reason, not with an exception.
        /// </summary>
        [Fact]
        public void InvalidWql_IsAnsweredWithAReason()
        {
            // arrange
            var workspace = Seed(nameof(InvalidWql_IsAnsweredWithAReason));
            var context = Board(workspace, new() { ["wql"] = "Summary ~ ~ (" });

            // act
            var list = new ObjectListWidget().Load(context);
            var count = new ObjectCountWidget().Load(context);

            // validation
            Assert.False(string.IsNullOrWhiteSpace(list.Error));
            Assert.Null(list.Items);
            Assert.False(string.IsNullOrWhiteSpace(count.Error));
        }

        /// <summary>
        /// The count counts the active objects of the board's kind and workspace only.
        /// </summary>
        [Fact]
        public void Count_KeepsToTheBoard()
        {
            // arrange
            var workspace = Seed(nameof(Count_KeepsToTheBoard));

            // act
            var issues = new ObjectCountWidget().Load(Board(workspace, []));
            var assets = new ObjectCountWidget().Load(Board(workspace, [], ObjectKind.Asset));

            // validation
            Assert.Equal(DashboardWidgetData.NumberShape, issues.Shape);
            Assert.Equal("3", issues.Value);
            Assert.Equal("1", assets.Value);
        }

        /// <summary>
        /// The filter the seeded insight dashboards use parses and narrows to the issues of a
        /// board that spans every kind.
        /// </summary>
        [Fact]
        public void Count_NarrowsAnInsightWideBoardByKind()
        {
            // arrange
            var workspace = Seed(nameof(Count_NarrowsAnInsightWideBoardByKind));

            // act
            var data = new ObjectCountWidget().Load(Board(workspace, new() { ["wql"] = "Kind = \"issue\"" }, kind: null));

            // validation
            Assert.Null(data.Error);
            Assert.Equal("3", data.Value);
        }

        /// <summary>
        /// The breakdown by class has one bar per class, the largest first.
        /// </summary>
        [Fact]
        public void Breakdown_GroupsByClass()
        {
            // arrange
            var workspace = Seed(nameof(Breakdown_GroupsByClass));

            // act
            var data = new ObjectBreakdownWidget().Load(Board(workspace, new() { ["groupBy"] = "class" }));

            // validation
            Assert.Equal(DashboardWidgetData.BarsShape, data.Shape);
            Assert.Equal(3, data.Total);
            Assert.Equal(["Bug", "Task"], data.Segments.Select(x => x.Label));
            Assert.Equal([2, 1], data.Segments.Select(x => x.Value));
        }

        /// <summary>
        /// The breakdown sums the groups past its limit into one.
        /// </summary>
        [Fact]
        public void Breakdown_SumsTheRestPastItsLimit()
        {
            // arrange
            var workspace = Seed(nameof(Breakdown_SumsTheRestPastItsLimit));

            // act
            var data = new ObjectBreakdownWidget().Load(Board(workspace, new() { ["groupBy"] = "assignee", ["limit"] = "1" }));

            // validation
            Assert.Equal(3, Assert.Single(data.Segments).Value);
        }

        /// <summary>
        /// The reader's work is what is assigned to them; nobody has none.
        /// </summary>
        [Fact]
        public void Assigned_ShowsTheReadersObjects()
        {
            // arrange
            var workspace = Seed(nameof(Assigned_ShowsTheReadersObjects));

            // act
            var mine = new AssignedObjectsWidget().Load(Board(workspace, [], identityId: AssigneeId));
            var nobody = new AssignedObjectsWidget().Load(Board(workspace, []));

            // validation
            Assert.Equal("DW-1", Assert.Single(mine.Items).Meta);
            Assert.Empty(nobody.Items);
        }

        /// <summary>
        /// The news are the workspace's blog posts, the newest first, with their opening as
        /// plain text, whatever kind the board stands for.
        /// </summary>
        [Fact]
        public void News_ListsTheLatestPosts()
        {
            // arrange
            var workspace = Seed(nameof(News_ListsTheLatestPosts));

            // act
            var data = new NewsWidget().Load(Board(workspace, []));

            // validation
            Assert.Equal(["Release 2.0 is out", "Welcome to the team"], data.Items.Select(x => x.Title));
            Assert.Equal("We start on Monday.", data.Items[1].Teaser);
            Assert.Null(data.Paging);
            Assert.Equal("Welcome to the team", Assert.Single(new NewsWidget().Load(Board(workspace, new() { ["limit"] = "1" }).WithOffset(1)).Items).Title);
        }

        /// <summary>
        /// A board without a readable workspace shows nothing.
        /// </summary>
        [Fact]
        public void NoWorkspace_ShowsNothing()
        {
            // arrange
            Seed(nameof(NoWorkspace_ShowsNothing));
            var context = new DashboardWidgetContext { Kind = ObjectKind.Issue, Link = x => "/" + x.Key };

            // act
            var count = new ObjectCountWidget().Load(context);
            var news = new NewsWidget().Load(context);

            // validation
            Assert.Equal("0", count.Value);
            Assert.Empty(news.Items);
        }

        /// <summary>
        /// The catalog finds a widget by its type id without case and offers every widget it
        /// knows in the add menus.
        /// </summary>
        [Fact]
        public void Catalog_FindsWidgetsWithoutCase()
        {
            // arrange
            CoreHubFixture.Initialize(nameof(Catalog_FindsWidgetsWithoutCase));

            // act
            var widget = CoreHub.DashboardWidgetManager.Get("KleeneStar_Objects");
            var offered = DashboardWidgetApi.AvailableWidgets().Select(x => x.Id).ToList();

            // validation
            Assert.IsType<ObjectListWidget>(widget);
            Assert.Null(CoreHub.DashboardWidgetManager.Get("widget_chart"));
            Assert.Contains("kleenestar_news", offered);
            Assert.DoesNotContain("widget_chart", offered);
        }

        /// <summary>
        /// A widget type the server narrows by the dashboard query is registered as queryable
        /// in the browser, and only such a type: otherwise the board would not draw it again
        /// when the search or the chips change, or would show a query surface that narrows
        /// nothing.
        /// </summary>
        [Fact]
        public void Catalog_RegistersTheQueryableWidgetsAsTheServerDeclaresThem()
        {
            // arrange
            var assembly = typeof(IDashboardWidget).Assembly;
            var resource = assembly.GetManifestResourceNames()
                .Single(x => x.Replace('\\', '.').EndsWith(".Assets.js.widgets.kleenestar.js", StringComparison.OrdinalIgnoreCase));
            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource));
            var script = reader.ReadToEnd();
            var widgets = assembly.GetTypes()
                .Where(x => x.IsPublic && x.IsSealed && typeof(IDashboardWidget).IsAssignableFrom(x))
                .Select(x => (IDashboardWidget)Activator.CreateInstance(x))
                .ToList();

            // act
            var registrations = System.Text.RegularExpressions.Regex.Matches(script,
                    @"DashboardWidgets\.register\(""(?<key>[^""]+)"",\s*\{(?<body>.*?)\r?\n\}\);",
                    System.Text.RegularExpressions.RegexOptions.Singleline)
                .ToDictionary(x => x.Groups["key"].Value, x => x.Groups["body"].Value.Contains("queryable: true"));

            // validation
            Assert.NotEmpty(widgets);
            Assert.All(widgets, widget => Assert.Equal(widget.FiltersObjects, registrations[widget.Key]));
        }

        /// <summary>
        /// The reference names one object by its key and says so when there is none.
        /// </summary>
        [Fact]
        public void ObjectReference_ShowsTheNamedObject()
        {
            // arrange
            var workspace = Seed(nameof(ObjectReference_ShowsTheNamedObject));

            // act
            var found = new ObjectReferenceWidget().Load(Board(workspace, new() { ["key"] = "dw-6" }));
            var unknown = new ObjectReferenceWidget().Load(Board(workspace, new() { ["key"] = "DW-99" }));
            var unset = new ObjectReferenceWidget().Load(Board(workspace, []));

            // validation
            var item = Assert.Single(found.Items);
            Assert.Equal("Welcome to the team", item.Title);
            Assert.Equal("We start on Monday.", item.Teaser);
            Assert.NotNull(unknown.Error);
            Assert.Empty(unset.Items);
        }

        /// <summary>
        /// The reader's reports and watched objects are theirs alone.
        /// </summary>
        [Fact]
        public void Reported_AndWatched_ShowNothingToNobody()
        {
            // arrange
            var workspace = Seed(nameof(Reported_AndWatched_ShowNothingToNobody));

            // act
            var reported = new ReportedObjectsWidget().Load(Board(workspace, []));
            var watched = new WatchedObjectsWidget().Load(Board(workspace, []));
            var mine = new WatchedObjectsWidget().Load(Board(workspace, [], identityId: AssigneeId));

            // validation
            Assert.Empty(reported.Items);
            Assert.Empty(watched.Items);
            Assert.Empty(mine.Items);
        }

        /// <summary>
        /// A list is a table of the columns the settings choose; key, last change and state
        /// stand unless switched off.
        /// </summary>
        [Fact]
        public void ObjectList_ShowsTheChosenColumns()
        {
            // arrange
            var workspace = Seed(nameof(ObjectList_ShowsTheChosenColumns));

            // act
            var standard = new ObjectListWidget().Load(Board(workspace, []));
            var chosen = new ObjectListWidget().Load(Board(workspace, new() { ["col_class"] = "true", ["col_updated"] = "false" }));

            // validation
            Assert.Equal(["key", "updated", "state"], standard.Columns.Select(x => x.Key));
            Assert.Equal(["key", "class", "state"], chosen.Columns.Select(x => x.Key));
            Assert.Equal(["DW-1", "Bug", null], chosen.Items[0].Cells.Select(x => x.Text));
        }

        /// <summary>
        /// With the hierarchy a child stands below its parent; a parent the filter left out
        /// is shown as context and not counted.
        /// </summary>
        [Fact]
        public void ObjectList_ArrangesByHierarchy()
        {
            // arrange
            var workspace = Seed(nameof(ObjectList_ArrangesByHierarchy));

            using (var db = CoreHubFixture.CreateDbContext(nameof(ObjectList_ArrangesByHierarchy)))
            {
                var parent = db.Objects.Single(x => x.Key == "DW-2");

                db.Objects.Single(x => x.Key == "DW-1").ParentId = parent.Id;
                db.SaveChanges();
            }

            // act
            var data = new ObjectListWidget().Load(Board(workspace, new() { ["hierarchy"] = "true", ["wql"] = "Summary ~ \"mail\"" }));

            // validation
            Assert.Equal(["DW-2", "DW-1", "DW-3"], data.Items.Select(x => x.Meta));
            Assert.Equal([0, 1, 0], data.Items.Select(x => x.Depth));
            Assert.Equal([true, false, false], data.Items.Select(x => x.Context));
        }
    }
}
