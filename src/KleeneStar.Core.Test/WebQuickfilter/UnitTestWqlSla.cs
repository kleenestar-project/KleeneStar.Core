using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Tests the WQL predicates over the service levels of an object (<see cref="WqlSla"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWqlSla
    {
        private static readonly Guid WorkspaceId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C5001");
        private static readonly Guid IncidentClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C5002");
        private static readonly Guid PageClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C5003");

        /// <summary>
        /// Tests what the predicates select, in the memory of the tests and on a migrated SQLite
        /// file, and that a condition compiled for objects in memory selects the same.
        /// </summary>
        /// <remarks>
        /// The policy "P1 incident" holds the incidents of the priority High to a first response
        /// within 30 minutes and a resolution within 4 hours, "VIP" those tagged so to a resolution
        /// within 10 hours. I-1 is 10 minutes old, I-2 26 minutes and I-3 two hours; I-4 waits for
        /// the customer, I-5 is closed. I-6 and I-7 are of low priority, I-7 is tagged and nine
        /// hours old. P-1 is a page, whose class has no policy. The stamps are UTC, so a clock read
        /// in the time of the server would breach the first response of I-1 east of Greenwich.
        /// </remarks>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the matches, blank for none.</param>
        [Theory]
        [InlineData("hasSla()", "I-1 I-2 I-3 I-4 I-5 I-7")]
        [InlineData("not hasSla()", "I-6 P-1")]
        [InlineData("slaBreached()", "I-3")]
        [InlineData("slaAtRisk()", "I-2 I-7")]
        [InlineData("slaPaused()", "I-4")]
        [InlineData("slaMet()", "I-5")]
        [InlineData("SLABREACHED(\" first RESPONSE \")", "I-3")]
        [InlineData("slaBreached(\"P1 incident\")", "I-3")]
        [InlineData("slaBreached(\"Resolution\")", "")]
        [InlineData("slaAtRisk(\"Resolution\")", "I-7")]
        [InlineData("slaAtRisk(\"VIP\") or slaPaused(\"P1 incident\")", "I-4 I-7")]
        [InlineData("hasSla(\"Draft\")", "")]
        [InlineData("hasSla(\"unknown\")", "")]
        [InlineData("slaAtRisk() and Summary ~ \"printer\"", "I-2")]
        [InlineData("isOpen() and not slaBreached() and Kind = \"issue\"", "I-1 I-2 I-4 I-6 I-7")]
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
        /// Tests that a wrong argument is refused, that a condition is read anew each time, because
        /// the clocks run, and that no field takes the name of a predicate.
        /// </summary>
        [Fact]
        public void ArgumentsAndCaching()
        {
            Run(nameof(ArgumentsAndCaching), false, () =>
            {
                foreach (var name in WqlSla.Names.Keys)
                {
                    Assert.True(WqlFilter.TryValidate<ObjectEntity>($"{name}()", out var error), error);
                    Assert.False(WqlFilter.TryValidate<ObjectEntity>($"{name}(12)", out _));
                    Assert.False(WqlFilter.TryValidate<ObjectEntity>($"{name}(\" \")", out _));
                    Assert.False(WqlFilter.TryValidate<ObjectEntity>($"{name}(\"a\", \"b\")", out _));
                    WqlFilter.Compile<ObjectEntity>($"{name}()", out var bound);
                    Assert.True(bound);
                    Assert.Null(ObjectFieldAttributes.NameOf(name));
                }
            });
        }

        /// <summary>
        /// Tests that the prompt offers the active policies and their targets, each name once.
        /// </summary>
        [Fact]
        public void Suggestions()
        {
            Run(nameof(Suggestions), false, () =>
            {
                Assert.Equal(["First response", "P1 incident", "Resolution", "VIP"], WqlSla.Suggest(null));
                Assert.Equal(["Resolution"], WqlSla.Suggest(" re"));
                Assert.Empty(WqlSla.Suggest("Dra"));
            });
        }

        /// <summary>
        /// Tests that one object evaluated alone, as the escalation rules and the report do it,
        /// stands as it does among all others.
        /// </summary>
        [Fact]
        public void OneObjectAsMany()
        {
            Run(nameof(OneObjectAsMany), false, () =>
            {
                foreach (var condition in Enum.GetValues<SlaCondition>())
                {
                    var alone = CoreHub.ObjectManager
                        .GetObjects(new Query<ObjectEntity>())
                        .Where(x => SlaEvaluations.For(x, DateTime.UtcNow).Any(y => y.Meets(condition)))
                        .Select(x => x.Id);

                    Assert.Equal(alone.Order(), CoreHub.SlaManager.GetObjectIds(condition).Order());
                }
            });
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
            CoreHubFixture.Initialize($"{nameof(UnitTestWqlSla)}.{name}");

            var previous = ModelHub.DatabaseSettings;
            var directory = sqlite ? Directory.CreateTempSubdirectory("kleenestar-sla-") : null;

            try
            {
                if (sqlite)
                {
                    ModelHub.DatabaseSettings = new Model.Settings.DatabaseSettings
                    {
                        Assembly = "KleeneStar.Model.Sqlite",
                        ConnectionString = $"Data Source={Path.Combine(directory.FullName, "sla.db")};Pooling=False"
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
        /// Seeds the policies and the objects the tests describe.
        /// </summary>
        /// <param name="db">The database.</param>
        private static void Seed(KleeneStarDbContext db)
        {
            var now = DateTime.UtcNow;
            var todo = new StatusCategory { Id = Guid.NewGuid(), Name = "ToDo" };
            var done = new StatusCategory { Id = Guid.NewGuid(), Name = "Done" };
            var open = new Status { Id = Guid.NewGuid(), Name = "Open", ClassId = IncidentClassId, CategoryId = todo.Id, State = StatusState.Active };
            var waiting = new Status { Id = Guid.NewGuid(), Name = "Waiting for customer", ClassId = IncidentClassId, CategoryId = todo.Id, State = StatusState.Active };
            var closed = new Status { Id = Guid.NewGuid(), Name = "Closed", ClassId = IncidentClassId, CategoryId = done.Id, State = StatusState.Active };
            var workflow = new Workflow
            {
                Id = Guid.NewGuid(),
                Name = "Incident",
                ClassId = IncidentClassId,
                State = WorkflowState.Active,
                WorkflowStatuses = [.. new[] { open, waiting, closed }.Select(x => new WorkflowStatus { StatusId = x.Id, IsStart = x == open, IsEnd = x == closed })]
            };
            var state = new Field { Id = Guid.NewGuid(), Name = "State", ClassId = IncidentClassId, FieldType = FieldType.Workflow, State = FieldState.Active, WorkflowId = workflow.Id };
            var priority = new Field { Id = Guid.NewGuid(), Name = "Priority", ClassId = IncidentClassId, FieldType = FieldType.Priority, State = FieldState.Active };

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "I", Name = "Incidents" });
            db.Classes.Add(new Class { Id = IncidentClassId, Name = "Incident", WorkspaceId = WorkspaceId, Kind = ObjectKind.Issue });
            db.Classes.Add(new Class { Id = PageClassId, Name = "Page", WorkspaceId = WorkspaceId, Kind = ObjectKind.Document });
            db.StatusCategories.AddRange(todo, done);
            db.Statuses.AddRange(open, waiting, closed);
            db.Workflows.Add(workflow);
            db.Fields.AddRange(state, priority);
            db.Priorities.Add(new Priority { Id = Guid.NewGuid(), Name = "High", ClassId = IncidentClassId });
            db.Priorities.Add(new Priority { Id = Guid.NewGuid(), Name = "Low", ClassId = IncidentClassId });

            void Agree(string name, SlaPolicyState policyState, SlaScopeRuleType type, string value, params (string Name, int Minutes)[] targets)
            {
                db.SlaPolicies.Add(new SlaPolicy
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    ClassId = IncidentClassId,
                    State = policyState,
                    PauseOn = "Waiting for customer",
                    Scope = [new SlaScopeRule { Id = Guid.NewGuid(), RuleType = type, Value = value }],
                    Targets = [.. targets.Select(x => new SlaTarget { Id = Guid.NewGuid(), Name = x.Name, TargetValue = x.Minutes, Unit = SlaTargetUnit.Minutes })]
                });
            }

            Agree("P1 incident", SlaPolicyState.Active, SlaScopeRuleType.Priority, "High", ("First response", 30), ("Resolution", 240));
            Agree("VIP", SlaPolicyState.Active, SlaScopeRuleType.Tag, "vip", ("Resolution", 600));
            Agree("Draft", SlaPolicyState.Draft, SlaScopeRuleType.Priority, "Low", ("Draft target", 1));

            void Add(string key, string summary, Guid classId, string kind, int created, int updated, Status status = null, string level = null, string tag = null)
            {
                var id = Guid.NewGuid();

                db.Objects.Add(new ObjectEntity(id) { Key = key, Summary = summary, WorkspaceId = WorkspaceId, ClassId = classId, Kind = kind, Created = now.AddMinutes(-created), Updated = now.AddMinutes(-updated) });

                if (status is not null)
                {
                    db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = id, FieldId = state.Id, Data = status.Name });
                    db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = id, FieldId = priority.Id, Data = level });
                }

                if (tag is not null)
                {
                    db.ObjectTags.Add(new ObjectTag { Id = Guid.NewGuid(), ObjectId = id, Name = tag, Created = now });
                }
            }

            Add("I-1", "Mail", IncidentClassId, ObjectKind.Issue, 10, 10, open, "High");
            Add("I-2", "The printer is loud", IncidentClassId, ObjectKind.Issue, 26, 20, open, "High");
            Add("I-3", "The printer is broken", IncidentClassId, ObjectKind.Issue, 120, 5, open, "High");
            Add("I-4", "Badge", IncidentClassId, ObjectKind.Issue, 120, 115, waiting, "High");
            Add("I-5", "Door", IncidentClassId, ObjectKind.Issue, 300, 290, closed, "High");
            Add("I-6", "Phone", IncidentClassId, ObjectKind.Issue, 7200, 7200, open, "Low");
            Add("I-7", "Network", IncidentClassId, ObjectKind.Issue, 540, 540, open, "Low", "vip");
            Add("P-1", "Handbook", PageClassId, ObjectKind.Document, 7200, 7200);

            db.SaveChanges();
        }
    }
}
