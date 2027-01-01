using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests the plan of the add-on <c>ks-gantt</c> (<see cref="EditorObjectPlan"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestEditorObjectPlan
    {
        private static readonly Guid WorkspaceId = Guid.Parse("ED1C0000-0000-4000-8000-000000000001");
        private static readonly Guid OtherId = Guid.Parse("ED1C0000-0000-4000-8000-000000000002");
        private static readonly Guid TaskClassId = Guid.Parse("ED1C0000-0000-4000-8000-000000000003");
        private static readonly Guid NoteClassId = Guid.Parse("ED1C0000-0000-4000-8000-000000000004");
        private static readonly Guid ReaderId = Guid.Parse("ED1C0000-0000-4000-8000-000000000005");
        private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Tests that the workspace, the kind and the condition choose the objects, and that the
        /// bars carry their dates below the container of their class.
        /// </summary>
        /// <param name="wql">The condition.</param>
        /// <param name="bars">The bars.</param>
        /// <param name="undated">The number of objects without a date.</param>
        [Theory]
        [InlineData(null, "P-1 P-2 P-3", 2)]
        [InlineData("Summary ~ \"build\"", "P-1", 1)]
        [InlineData("Key = \"P-4\"", "", 1)]
        [InlineData("Key = \"P-404\"", "", 0)]
        public void Selection(string wql, string bars, int undated)
        {
            Seed(nameof(Selection));

            var plan = Read(wql);

            Assert.Equal(bars.Split(' ', StringSplitOptions.RemoveEmptyEntries), Bars(plan));
            Assert.Equal(undated, plan.Undated);
            Assert.False(plan.Truncated);
        }

        /// <summary>
        /// Tests the dates of the bars: a deadline alone reaches back to when the object was
        /// raised, a start alone is a milestone, and each stands below its class.
        /// </summary>
        [Fact]
        public void Dates()
        {
            Seed(nameof(Dates));

            var tasks = Read(null).Tasks;

            Assert.Equal("Task", tasks[0].Label);
            Assert.All(tasks.Skip(1), x => Assert.Equal(tasks[0].Id, x.ParentId));
            Assert.Equal(["2026-12-05", "2026-12-01", "2026-12-20"], tasks.Skip(1).Select(x => x.Start));
            Assert.Equal(["2026-12-09", "2026-12-11", "2026-12-20"], tasks.Skip(1).Select(x => x.End));
            Assert.Equal(0, tasks[3].Duration);
        }

        /// <summary>
        /// Tests that an unknown workspace selects nothing.
        /// </summary>
        [Fact]
        public void UnknownWorkspace()
        {
            Seed(nameof(UnknownWorkspace));

            var plan = EditorObjectPlan.Read(new EditorObjectFilter("NOPE"), Guid.Empty);

            Assert.Empty(plan.Tasks);
            Assert.Empty(plan.Links);
            Assert.Null(plan.Calendar);
            Assert.Equal(0, plan.Undated);
        }

        /// <summary>
        /// Tests that a hidden object is neither on the plan nor among the ones counted.
        /// </summary>
        [Fact]
        public void HiddenObjects()
        {
            Seed(nameof(HiddenObjects));

            using (var db = CoreHubFixture.CreateDbContext(nameof(HiddenObjects)))
            {
                // a level that names no group is closed to everyone
                var level = new Model.Entities.SecurityLevel { Id = Guid.NewGuid(), Name = "Secret", ClassId = TaskClassId };

                db.SecurityLevels.Add(level);
                db.Objects.Single(x => x.Key == "P-1").SecurityLevelId = level.Id;
                db.Objects.Single(x => x.Key == "P-4").SecurityLevelId = level.Id;
                db.SaveChanges();
            }

            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
            var plan = Read(null);

            Assert.Equal(["P-2", "P-3"], Bars(plan));
            Assert.Equal(1, plan.Undated);
        }

        /// <summary>
        /// Tests that more bars than a page shows are cut off and told.
        /// </summary>
        [Fact]
        public void ManyObjects()
        {
            Seed(nameof(ManyObjects));

            using (var db = CoreHubFixture.CreateDbContext(nameof(ManyObjects)))
            {
                var due = db.Fields.Single(x => x.Name == "End").Id;

                foreach (var number in Enumerable.Range(100, EditorObjectPlan.MaxBars))
                {
                    var id = Guid.NewGuid();

                    db.Objects.Add(new ObjectEntity(id) { Key = $"P-{number}", Summary = "more", Kind = ObjectKind.Issue, WorkspaceId = WorkspaceId, ClassId = TaskClassId, Created = Now.AddDays(1) });
                    db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = id, FieldId = due, Data = "2026-12-24" });
                }

                db.SaveChanges();
            }

            var plan = Read(null);

            Assert.True(plan.Truncated);
            Assert.Equal(EditorObjectPlan.MaxBars, Bars(plan).Count);
            Assert.Equal(2, plan.Undated);
        }

        /// <summary>
        /// Reads the plan of the issues of the workspace.
        /// </summary>
        private static EditorObjectPlanResult Read(string wql)
        {
            return EditorObjectPlan.Read(new EditorObjectFilter("P", Kind: "issue", Wql: wql), Guid.Empty);
        }

        /// <summary>
        /// Returns the keys of the bars, without the containers.
        /// </summary>
        private static List<string> Bars(EditorObjectPlanResult plan)
        {
            return [.. plan.Tasks.Where(x => x.Start is not null).Select(x => x.Label.Split(' ')[0])];
        }

        /// <summary>
        /// Seeds three objects with dates and two without, one of a class that has no date.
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

            var start = new Model.Entities.Field { Id = Guid.NewGuid(), Name = "Start", FieldType = FieldType.Date, ClassId = TaskClassId, State = FieldState.Active };
            var end = new Model.Entities.Field { Id = Guid.NewGuid(), Name = "End", FieldType = FieldType.Date, ClassId = TaskClassId, State = FieldState.Active };
            var minute = 0;

            void Add(string key, string summary, Guid classId, string from = null, string to = null, Guid? workspaceId = null, string kind = ObjectKind.Issue)
            {
                var id = Guid.NewGuid();

                db.Objects.Add(new ObjectEntity(id) { Key = key, Summary = summary, Kind = kind, WorkspaceId = workspaceId ?? WorkspaceId, ClassId = classId, Created = Now.AddMinutes(minute++), Updated = Now });

                if (from is not null)
                {
                    db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = id, FieldId = start.Id, Data = from });
                }

                if (to is not null)
                {
                    db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = id, FieldId = end.Id, Data = to });
                }
            }

            db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", UserName = "reader", Email = "reader@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "P", Name = "Plan" });
            db.Workspaces.Add(new Workspace { Id = OtherId, Key = "Q", Name = "Other" });
            db.Classes.Add(new Model.Entities.Class { Id = TaskClassId, Name = "Task", WorkspaceId = WorkspaceId, Kind = ObjectKind.Issue });
            db.Classes.Add(new Model.Entities.Class { Id = NoteClassId, Name = "Note", WorkspaceId = WorkspaceId, Kind = ObjectKind.Issue });
            db.Fields.AddRange(start, end);

            Add("P-1", "build it", TaskClassId, "2026-12-05", "2026-12-09");
            Add("P-2", "test it", TaskClassId, to: "2026-12-11");
            Add("P-3", "ship it", TaskClassId, "2026-12-20");
            Add("P-4", "build later", TaskClassId);
            Add("P-5", "a note", NoteClassId);
            Add("P-6", "a page", TaskClassId, "2026-12-05", kind: ObjectKind.Document);
            Add("Q-1", "elsewhere", TaskClassId, "2026-12-05", workspaceId: OtherId);
            db.SaveChanges();
        }
    }
}
