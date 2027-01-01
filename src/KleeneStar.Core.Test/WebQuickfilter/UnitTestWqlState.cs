using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Tests the WQL predicates for finished and unfinished objects (<see cref="WqlState"/>), and
    /// that a filter written in WQL selects what the former settings of an editor add-on did.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWqlState
    {
        private static readonly Guid WorkspaceId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4001");
        private static readonly Guid TicketClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4002");
        private static readonly Guid PageClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4003");
        private static readonly Guid OtherWorkspaceId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4004");
        private static readonly Guid OtherClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4005");
        private static readonly Guid ReaderId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4006");
        private static readonly Guid ClosedId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C4007");

        /// <summary>
        /// Tests what the predicates select, in the memory of the tests and on a migrated SQLite
        /// file, and that a condition compiled for objects in memory selects the same.
        /// </summary>
        /// <remarks>
        /// T-1 is new and T-2 closed by the name of its state, T-3 by the id of it, T-4 by the
        /// name of the category alone; T-5 has an empty state and T-6 none. P-1 is a page without
        /// a workflow. O-1 is resolved, which is done in its class; T-7 says so too, where no
        /// state of its class is called that.
        /// </remarks>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the matches, blank for none.</param>
        [Theory]
        [InlineData("isDone()", "O-1 T-2 T-3 T-4")]
        [InlineData("isOpen()", "P-1 T-1 T-5 T-6 T-7")]
        [InlineData("ISDONE()", "O-1 T-2 T-3 T-4")]
        [InlineData("not isDone()", "P-1 T-1 T-5 T-6 T-7")]
        [InlineData("not isOpen()", "O-1 T-2 T-3 T-4")]
        [InlineData("isOpen() and isDone()", "")]
        [InlineData("isDone() and Kind = \"issue\" and not Key = \"O-1\"", "T-2 T-3 T-4")]
        [InlineData("isDone() or Key = \"P-1\"", "O-1 P-1 T-2 T-3 T-4")]
        public void Filter(string wql, string expected)
        {
            foreach (var sqlite in new[] { false, true })
            {
                Run(nameof(Filter) + wql, sqlite, () =>
                {
                    var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);

                    Assert.False(statement.HasErrors, statement.Error?.Message);

                    var stored = Keys(CoreHub.ObjectManager.GetObjects(statement.ToQuery(WqlQueryMode.Translatable)));
                    var inMemory = Keys(WqlFilter.Apply(wql, CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>())));

                    Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), stored);
                    Assert.Equal(stored, inMemory);
                });
            }
        }

        /// <summary>
        /// Tests that a call with an argument is refused, and that a condition is read anew each
        /// time, because the states change.
        /// </summary>
        [Fact]
        public void ArgumentsAndCaching()
        {
            Run(nameof(ArgumentsAndCaching), false, () =>
            {
                var parser = WqlWithin.CreateParser<ObjectEntity>();

                Assert.True(parser.Parse("isOpen(\"x\")").HasErrors);
                Assert.True(parser.Parse("isDone(1)").HasErrors);
                Assert.True(parser.Parse("isDone").HasErrors);
                WqlFilter.Compile<ObjectEntity>("isOpen()", out var bound);
                Assert.True(bound);
                Assert.Null(ObjectFieldAttributes.NameOf("isOpen"));
                Assert.Null(ObjectFieldAttributes.NameOf("Is Done"));
            });
        }

        /// <summary>
        /// Tests that the statement the settings dialog writes for the former settings of an
        /// add-on (<c>upgradeFilter</c> in <c>editor/addons/common.js</c>) lists and counts what
        /// these settings did.
        /// </summary>
        /// <param name="wql">The statement as the dialog writes it.</param>
        /// <param name="expected">The keys, changed last first unless the statement orders them.</param>
        /// <param name="class">The former class.</param>
        /// <param name="kind">The former kind.</param>
        /// <param name="state">The former state.</param>
        /// <param name="mine">Whether only the objects of the reader were asked for.</param>
        /// <param name="condition">The former additional statement.</param>
        [Theory]
        [InlineData("Workspace.Key = \"T\"", "T-7 T-6 T-5 T-4 T-3 T-2 T-1 P-1")]
        [InlineData("Workspace.Key = \"T\" and Kind = \"issue\" and isOpen()", "T-7 T-6 T-5 T-1", null, "issue", "open")]
        [InlineData("Workspace.Key = \"T\" and Class.Name = \"ticket\" and isDone()", "T-4 T-3 T-2", "ticket", "any", "done")]
        [InlineData("Workspace.Key = \"T\" and Kind = \"issue\" and Assignee = currentUser()", "T-6 T-1", null, "issue", null, true)]
        [InlineData("Workspace.Key = \"T\" and isOpen() and (Key = \"T-1\" or Key = \"T-2\" or Key = \"T-6\") order by Key take 1", "T-1 T-6", null, null, "open", false, "Key = \"T-1\" or Key = \"T-2\" or Key = \"T-6\" order by Key take 1")]
        [InlineData("Workspace.Key = \"T\" and isDone() order by Key", "T-2 T-3 T-4", null, null, "done", false, "order by Key")]
        [InlineData("Workspace.Key = \"T\" and isOpen() and ~ \"printer\"", "T-1", null, null, "open", false, "~ \"printer\"")]
        public void FormerSettings(string wql, string expected, string @class = null, string kind = null, string state = null, bool mine = false, string condition = null)
        {
            foreach (var sqlite in new[] { false, true })
            {
                Run(nameof(FormerSettings) + wql, sqlite, () =>
                {
                    using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);

                    foreach (var hierarchy in new[] { false, true })
                    {
                        var former = EditorObjectQuery.Run(new EditorObjectFilter("T", @class, kind, state, mine, condition, 50, hierarchy), ReaderId);
                        var today = EditorObjectQuery.Run(new EditorObjectFilter(Wql: wql, Max: 50, Hierarchy: hierarchy), ReaderId);

                        Assert.True(EditorObjectQuery.TryValidate(wql, out var error), error);
                        Assert.Equal(expected, string.Join(" ", today.Items.Select(x => x.Object.Key)));
                        Assert.Equal(expected, string.Join(" ", former.Items.Select(x => x.Object.Key)));
                        Assert.Equal(today.Items.Count, today.Total);
                        Assert.Equal(former.Total, today.Total);
                        Assert.Equal(today.Items.Select(x => x.Category?.Name), former.Items.Select(x => x.Category?.Name));
                    }

                    // the number counts every match, however few are shown
                    Assert.Equal(expected.Split(' ').Length, EditorObjectQuery.Run(new EditorObjectFilter(Wql: wql, Max: 1), ReaderId).Total);
                });
            }
        }

        /// <summary>
        /// Returns the keys of objects in alphabetical order.
        /// </summary>
        /// <param name="objects">The objects.</param>
        /// <returns>The keys.</returns>
        private static List<string> Keys(IEnumerable<ObjectEntity> objects)
        {
            return [.. objects.Select(x => x.Key).Order(StringComparer.Ordinal)];
        }

        /// <summary>
        /// Runs a test on seeded data.
        /// </summary>
        /// <param name="name">The name of the test, unique per call.</param>
        /// <param name="sqlite">Whether the data is on a migrated SQLite file rather than in memory.</param>
        /// <param name="test">The test.</param>
        private static void Run(string name, bool sqlite, Action test)
        {
            CoreHubFixture.Initialize($"{nameof(UnitTestWqlState)}.{name}");

            var previous = ModelHub.DatabaseSettings;
            var directory = sqlite ? Directory.CreateTempSubdirectory("kleenestar-state-") : null;

            try
            {
                if (sqlite)
                {
                    ModelHub.DatabaseSettings = new Model.Settings.DatabaseSettings
                    {
                        Assembly = "KleeneStar.Model.Sqlite",
                        ConnectionString = $"Data Source={Path.Combine(directory.FullName, "state.db")};Pooling=False"
                    };
                }

                using (var db = ModelHub.CreateDbContext())
                {
                    if (sqlite)
                    {
                        Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.Migrate(db.Database);
                    }

                    Seed(db);
                }

                test();
            }
            finally
            {
                ModelHub.DatabaseSettings = previous;
                directory?.Delete(true);
            }
        }

        /// <summary>
        /// Seeds two workspaces whose classes call their finished state differently.
        /// </summary>
        /// <param name="db">The database.</param>
        private static void Seed(KleeneStarDbContext db)
        {
            var now = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
            var todo = new StatusCategory { Id = Guid.NewGuid(), Name = "ToDo" };
            var done = new StatusCategory { Id = Guid.NewGuid(), Name = "Done" };
            var state = new Field { Id = Guid.NewGuid(), Name = "State", ClassId = TicketClassId, FieldType = FieldType.Workflow, State = FieldState.Active };
            var otherState = new Field { Id = Guid.NewGuid(), Name = "State", ClassId = OtherClassId, FieldType = FieldType.Workflow, State = FieldState.Active };
            var minutes = 0;

            db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", UserName = "reader", Email = "reader@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "T", Name = "Tickets" });
            db.Workspaces.Add(new Workspace { Id = OtherWorkspaceId, Key = "O", Name = "Other" });
            db.Classes.Add(new Class { Id = TicketClassId, Name = "Ticket", WorkspaceId = WorkspaceId, Kind = ObjectKind.Issue });
            db.Classes.Add(new Class { Id = PageClassId, Name = "Page", WorkspaceId = WorkspaceId, Kind = ObjectKind.Document });
            db.Classes.Add(new Class { Id = OtherClassId, Name = "Request", WorkspaceId = OtherWorkspaceId, Kind = ObjectKind.Issue });
            db.StatusCategories.AddRange(todo, done);
            db.Statuses.Add(new Status { Id = Guid.NewGuid(), Name = "New", ClassId = TicketClassId, CategoryId = todo.Id, State = StatusState.Active });
            db.Statuses.Add(new Status { Id = ClosedId, Name = "Closed", ClassId = TicketClassId, CategoryId = done.Id, State = StatusState.Active });
            db.Statuses.Add(new Status { Id = Guid.NewGuid(), Name = "Resolved", ClassId = OtherClassId, CategoryId = done.Id, State = StatusState.Active });
            db.Fields.AddRange(state, otherState);

            void Add(string key, string summary, Guid workspaceId, Guid classId, string kind, Field field = null, string data = null, bool mine = false)
            {
                var id = Guid.NewGuid();

                db.Objects.Add(new ObjectEntity(id) { Key = key, Summary = summary, WorkspaceId = workspaceId, ClassId = classId, Kind = kind, AssigneeId = mine ? ReaderId : null, Created = now, Updated = now.AddMinutes(minutes++) });

                if (field is not null)
                {
                    db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = id, FieldId = field.Id, Data = data });
                }
            }

            Add("P-1", "Handbook", WorkspaceId, PageClassId, ObjectKind.Document, mine: true);
            Add("T-1", "The printer is broken", WorkspaceId, TicketClassId, ObjectKind.Issue, state, "New", mine: true);
            Add("T-2", "The printer is loud", WorkspaceId, TicketClassId, ObjectKind.Issue, state, "Closed");
            Add("T-3", "Mail", WorkspaceId, TicketClassId, ObjectKind.Issue, state, ClosedId.ToString());
            Add("T-4", "Phone", WorkspaceId, TicketClassId, ObjectKind.Issue, state, "done");
            Add("T-5", "Network", WorkspaceId, TicketClassId, ObjectKind.Issue, state, "");
            Add("T-6", "Badge", WorkspaceId, TicketClassId, ObjectKind.Issue, mine: true);
            Add("T-7", "Door", WorkspaceId, TicketClassId, ObjectKind.Issue, state, "Resolved");
            Add("O-1", "Chair", OtherWorkspaceId, OtherClassId, ObjectKind.Issue, otherState, "Resolved");

            db.SaveChanges();
        }
    }
}
