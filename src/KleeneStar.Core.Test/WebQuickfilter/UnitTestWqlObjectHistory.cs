using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.History;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using SecurityLevelEntity = KleeneStar.Model.Entities.SecurityLevel;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Tests the search for former values in the commit chains (<see cref="WqlObjectHistory"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWqlObjectHistory
    {
        private static readonly Guid WorkspaceId = Guid.Parse("4D1B7A52-6C0E-4B8F-A7D1-0C52E8F93001");
        private static readonly Guid ClassId = Guid.Parse("4D1B7A52-6C0E-4B8F-A7D1-0C52E8F93002");
        private static readonly Guid SecretLevelId = Guid.Parse("4D1B7A52-6C0E-4B8F-A7D1-0C52E8F93003");
        private static readonly Guid PriorityId = Guid.Parse("4D1B7A52-6C0E-4B8F-A7D1-0C52E8F93004");
        private static readonly Guid EstimateId = Guid.Parse("4D1B7A52-6C0E-4B8F-A7D1-0C52E8F93005");
        private static readonly Guid MaxId = Guid.Parse("4D1B7A52-6C0E-4B8F-A7D1-0C52E8F93011");
        private static readonly Guid ErikaId = Guid.Parse("4D1B7A52-6C0E-4B8F-A7D1-0C52E8F93012");

        /// <summary>
        /// The statements with the keys of the objects they find.
        /// </summary>
        private static readonly (string Wql, string Expected)[] Statements =
        [
            ("Assignee was \"Max Power\"", "H-1 H-2 H-3 H-5"),
            ("Assignee.Name was \"Max Power\"", "H-1 H-2 H-3 H-5"),
            ("Assignee was \"Max Power\" and Assignee != \"Max Power\"", "H-1 H-5"),
            ("Assignee != \"Max Power\"", "H-1 H-4 H-5 H-6"),
            ("not Assignee = \"Max Power\"", "H-1 H-4 H-5 H-6"),
            ("Assignee = \"Max Power\"", "H-2 H-3"),
            ("Assignee was not \"Max Power\"", "H-4 H-6"),
            ("Assignee was in (\"Max Power\", \"Erika Muster\")", "H-1 H-2 H-3 H-4 H-5 H-6"),
            ("Assignee was not in (\"Max Power\", \"Erika Muster\")", ""),
            ("Assignee was \"Nobody\"", ""),
            ("Assignee was null", "H-2 H-5 H-6"),
            ("Assignee was currentUser()", "H-1 H-4 H-6"),
            ("Assignee was \"Max Power\" during (\"2026-01-10\", \"2026-01-20\")", "H-1 H-3 H-5"),
            ("Assignee was \"Max Power\" after \"2026-02-05\"", "H-2 H-3"),
            ("Assignee was \"Max Power\" before \"2026-01-01\"", ""),
            ("Assignee was \"Max Power\" by \"Erika Muster\"", "H-1 H-2"),
            ("Assignee was \"Max Power\" after \"2026-02-05\" by \"Erika Muster\"", "H-2"),
            ("Assignee was \"Max Power\" by \"Max Power\"", ""),
            ("Assignee changed", "H-1 H-2 H-5 H-6"),
            ("not Assignee changed", "H-3 H-4"),
            ("Assignee changed by \"Max Power\"", "H-1"),
            ("Assignee changed by \"Gone\"", "H-6"),
            ("Assignee changed before \"2026-02-01\"", ""),
            ("Assignee changed during (\"2026-02-01\", \"2026-02-01\")", "H-1 H-5"),
            ("Summary was \"Old\"", "H-4"),
            ("Summary was \"New\"", "H-4"),
            ("State was Archived", "H-2"),
            ("State was Archived and State = Active", "H-2"),
            ("Parent.Key was \"H-1\"", "H-6"),
            ("Parent.Key was \"X-1\"", ""),
            ("SecurityLevel was \"Secret\"", "H-3"),
            ("Priority was \"Low\"", "H-1"),
            ("Priority was \"High\"", "H-1 H-2"),
            ("Priority was \"Low\" after \"2026-03-02\"", ""),
            ("Priority changed after \"2026-02-15\"", "H-1"),
            ("Priority was null", "H-3 H-4 H-5 H-6"),
            ("Estimate was 3", "H-4"),
            ("Estimate was in (5, 8)", "H-4"),
            ("Estimate was 4", ""),
            ("Assignee was \"Max Power\" before \"2025-01-01\"", ""),
            ("Assignee was \"Max Power\" before \"2026-01-02\"", "H-1 H-3 H-5"),
            ("Parent.Key was null before \"2026-02-01\"", "H-1 H-2 H-3 H-4 H-5"),
            ("Parent.Key was not null", ""),
            ("Parent changed", "H-6"),
            ("SecurityLevel was null", "H-1 H-2 H-3 H-4 H-5 H-6"),
            ("Assignee was null before \"2026-02-01\"", "H-2 H-6"),
            ("Parent.Key = \"X-1\"", ""),
            ("Parent = \"X-1\"", ""),
            ("Parent.Key != null", ""),
            ("Parent.State = Active", ""),
            ("Parent.Key = null", "H-1 H-2 H-3 H-4 H-5 H-6")
        ];

        /// <summary>
        /// Tests what the conditions find, in the memory of the tests and on a migrated SQLite
        /// file, and that the store and the memory answer alike.
        /// </summary>
        /// <param name="sqlite">Whether the test runs on SQLite.</param>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Find(bool sqlite)
        {
            // arrange
            CoreHubFixture.Initialize($"{nameof(UnitTestWqlObjectHistory)}.{nameof(Find)}");
            var previous = ModelHub.DatabaseSettings;
            var directory = Directory.CreateTempSubdirectory("kleenestar-history-");

            try
            {
                if (sqlite)
                {
                    ModelHub.DatabaseSettings = new Model.Settings.DatabaseSettings
                    {
                        Assembly = "KleeneStar.Model.Sqlite",
                        ConnectionString = $"Data Source={Path.Combine(directory.FullName, "history.db")};Pooling=False"
                    };
                }

                Seed(sqlite);

                using var identity = CoreHub.SessionManager.BeginIdentity(ErikaId);
                var all = CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>()).ToList();
                var accounts = CoreHub.IdentityManager.GetIdentities(new Query<Identity>()).ToDictionary(x => x.Id);

                // the manager answers no assignee, which a comparison in memory reads
                foreach (var item in all)
                {
                    item.Assignee = item.AssigneeId is { } id ? accounts[id] : null;
                }

                // act
                var results = Statements.Select(x =>
                {
                    var statement = Parser().Parse(x.Wql);
                    Assert.False(statement.HasErrors, $"{x.Wql}: {statement.Error?.Message}");
                    var stored = CoreHub.ObjectManager.GetObjects(statement.ToQuery(WqlQueryMode.Translatable)).Select(o => o.Key).Order();
                    // guarded as WqlFilter does it, since no manager reads here
                    var inMemory = all.AsQueryable().Where(ObjectReferenceGuard.Guard(statement.ToQuery().Filters.Single())).Select(o => o.Key).Order();

                    return (x.Wql, x.Expected, Stored: string.Join(' ', stored), InMemory: string.Join(' ', inMemory));
                }).ToList();

                // validation
                Assert.Equal(results.Select(x => $"{x.Wql}: {x.Expected}"), results.Select(x => $"{x.Wql}: {x.Stored}"));
                Assert.Equal(results.Select(x => $"{x.Wql}: {x.Expected}"), results.Select(x => $"{x.Wql}: {x.InMemory}"));
            }
            finally
            {
                ModelHub.DatabaseSettings = previous;
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Tests that a security level cleared by the deletion of the level, which no commit
        /// tells of, is found as no value now.
        /// </summary>
        [Fact]
        public void DeletedSecurityLevel()
        {
            // arrange
            CoreHubFixture.Initialize($"{nameof(UnitTestWqlObjectHistory)}.{nameof(DeletedSecurityLevel)}");
            Seed(false);
            var level = new SecurityLevelEntity { Id = Guid.NewGuid(), Name = "Internal", ClassId = ClassId };

            using (var db = ModelHub.CreateDbContext())
            {
                var item = db.Objects.First(x => x.Key == "H-1");
                var commit = new Commit { ObjectId = item.Id, ObjectKey = item.Key, Number = 9, Type = CommitType.Created, Created = new DateTime(2026, 1, 1, 12, 0, 0) };

                item.SecurityLevelId = level.Id;
                commit.Changes.Add(new Change { CommitId = commit.Id, Name = ObjectProperty.SecurityLevel, NewValue = level.Id.ToString() });
                db.SecurityLevels.Add(level);
                db.Commits.Add(commit);
                db.SaveChanges();
            }

            string[] ask(string wql) => [.. CoreHub.ObjectManager.GetObjects(Parser().Parse(wql).ToQuery(WqlQueryMode.Translatable)).Select(x => x.Key)];

            // act
            using var system = CoreHub.SecurityLevelManager.BeginUnrestricted();
            var before = ask("SecurityLevel was null");
            ModelHub.Remove(level);
            var after = ask("SecurityLevel was null");

            // validation
            Assert.DoesNotContain("H-1", before);
            Assert.Contains("H-1", after);
        }

        /// <summary>
        /// Tests that conditions evaluated in memory and orderings tell nothing of a hidden
        /// parent, and that the system still reaches it.
        /// </summary>
        [Fact]
        public void HiddenParent()
        {
            // arrange
            CoreHubFixture.Initialize($"{nameof(UnitTestWqlObjectHistory)}.{nameof(HiddenParent)}");
            Seed(false);
            const string wql = "Parent.Key = \"X-1\"";
            string[] keys(string text) => [.. CoreHub.ObjectManager.GetObjects(Parser().Parse(text).ToQuery(WqlQueryMode.Translatable)).Select(x => x.Key)];

            // act
            string[] stored, inMemory, ordered, system;
            bool bound;

            using (CoreHub.SessionManager.BeginIdentity(ErikaId))
            {
                var all = CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>()).ToList();

                stored = keys(wql);
                inMemory = [.. WqlFilter.Apply(WqlFilter.Compile<ObjectEntity>(wql, out bound), all).Select(x => x.Key)];
                ordered = keys("order by Parent.Key desc, Key asc take 3");
            }

            using (CoreHub.SecurityLevelManager.BeginUnrestricted())
            {
                system = keys(wql);
            }

            // validation
            Assert.Empty(stored);
            Assert.Empty(inMemory);
            Assert.True(bound);
            Assert.Equal(["H-1", "H-2", "H-3"], ordered);
            Assert.Equal(["H-3"], system);
        }

        /// <summary>
        /// Tests that an attribute without a recorded history is refused.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("Class.Name was \"Task\"")]
        [InlineData("Updated changed")]
        [InlineData("Workspace was \"History\"")]
        public void Refuse(string wql)
        {
            // arrange
            CoreHubFixture.Initialize($"{nameof(UnitTestWqlObjectHistory)}.{nameof(Refuse)}");

            // act
            var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.Equal("webexpress.webindex:wql.history_attribute", statement.Error.Message);
        }

        /// <summary>
        /// Tests that a compiled condition on former values is told as one that must not be kept.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("Assignee was \"Max Power\"")]
        [InlineData("Summary = \"a\" and not (State changed)")]
        [InlineData("Assignee was not in (\"Max Power\")")]
        public void Bound(string wql)
        {
            // arrange
            CoreHubFixture.Initialize($"{nameof(UnitTestWqlObjectHistory)}.{nameof(Bound)}");

            // act
            var condition = WqlFilter.Compile<ObjectEntity>(wql, out var bound);

            // validation
            Assert.NotNull(condition);
            Assert.True(bound);
        }

        /// <summary>
        /// Tests that the history of a class the reader is refused is not answered. The fixture
        /// knows no policies, so any grant on the class refuses the reader.
        /// </summary>
        [Fact]
        public void Permission()
        {
            // arrange
            CoreHubFixture.Initialize($"{nameof(UnitTestWqlObjectHistory)}.{nameof(Permission)}");
            Seed(false);
            using var identity = CoreHub.SessionManager.BeginIdentity(ErikaId);
            var query = new WqlHistoryQuery("Assignee", typeof(string), x => Equals(x, "Max Power"));

            // act
            var open = WqlObjectHistory.Provider.Find(query).ToList();

            using (var db = ModelHub.CreateDbContext())
            {
                var group = new Group { Id = Guid.NewGuid(), Name = "Others" };
                db.Groups.Add(group);
                db.PermissionAssignments.Add(NewGrant(group.Id));
                db.SaveChanges();
            }

            ContentVisibility.Invalidate();
            var refused = WqlObjectHistory.Provider.Find(query).ToList();

            // validation
            Assert.NotEmpty(open);
            Assert.Empty(refused);
        }

        /// <summary>
        /// Creates a grant on the class, to a group the reader is not in.
        /// </summary>
        /// <param name="groupId">The group.</param>
        /// <returns>The grant.</returns>
        private static PermissionAssignment NewGrant(Guid groupId)
        {
            return new PermissionAssignment
            {
                Scope = PermissionScope.Class,
                ScopeId = ClassId.ToString(),
                GroupId = groupId,
                Policy = "object_view_policy",
                Created = DateTime.UtcNow
            };
        }

        /// <summary>
        /// Builds a parser that knows the fields, which the index manager of a host hands over.
        /// </summary>
        /// <returns>The parser.</returns>
        private static WqlParser<ObjectEntity> Parser()
        {
            var parser = WqlWithin.CreateParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.All())
            {
                parser.RegisterAttribute(attribute);
            }

            return parser;
        }

        /// <summary>
        /// Writes the objects and their chains.
        /// </summary>
        /// <remarks>
        /// H-1 went from Max to Erika, H-2 from nobody to Max, H-3 has Max without any history,
        /// H-4 always had Erika, H-5 lost Max in a chain that does not begin with its creation,
        /// H-6 went from a deleted account to Erika. X-1 is hidden from the reader.
        /// </remarks>
        /// <param name="migrate">Whether the database is created by the migrations.</param>
        private static void Seed(bool migrate)
        {
            using var db = ModelHub.CreateDbContext();

            if (migrate)
            {
                db.Database.Migrate();
            }

            db.Identities.Add(new Identity { Id = MaxId, Name = "Max Power", UserName = "max", Email = "max@example.test", PasswordHash = "x" });
            db.Identities.Add(new Identity { Id = ErikaId, Name = "Erika Muster", UserName = "erika", Email = "erika@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "H", Name = "History" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Task", WorkspaceId = WorkspaceId });
            db.Fields.Add(new Field { Id = PriorityId, Name = "Priority", ClassId = ClassId, FieldType = FieldType.Text });
            db.Fields.Add(new Field { Id = EstimateId, Name = "Estimate", ClassId = ClassId, FieldType = FieldType.Number });
            // a level that names no group is closed to everyone
            db.SecurityLevels.Add(new SecurityLevelEntity { Id = SecretLevelId, Name = "Secret", ClassId = ClassId });

            var ids = new[] { "H-1", "H-2", "H-3", "H-4", "H-5", "H-6", "X-1" }.ToDictionary(x => x, _ => Guid.NewGuid());
            var assignees = new Dictionary<string, Guid?> { ["H-1"] = ErikaId, ["H-2"] = MaxId, ["H-3"] = MaxId, ["H-4"] = ErikaId, ["H-6"] = ErikaId, ["X-1"] = MaxId };

            foreach (var (key, id) in ids)
            {
                db.Objects.Add(new ObjectEntity
                {
                    Id = id,
                    Key = key,
                    Summary = key == "H-4" ? "New" : key,
                    Created = new DateTime(2026, 1, 1, 12, 0, 0),
                    WorkspaceId = WorkspaceId,
                    ClassId = ClassId,
                    AssigneeId = assignees.GetValueOrDefault(key),
                    SecurityLevelId = key == "X-1" ? SecretLevelId : null,
                    // hidden from the reader, and told by no change
                    ParentId = key == "H-3" ? ids["X-1"] : null
                });
            }

            var numbers = new Dictionary<string, int>();

            void Commit(string key, string day, Guid author, params (string Name, Guid? FieldId, string Old, string New)[] changes)
            {
                var number = numbers[key] = numbers.GetValueOrDefault(key) + 1;
                var commit = new Commit
                {
                    ObjectId = ids[key],
                    ObjectKey = key,
                    Number = number,
                    Type = day == "2026-01-01" ? CommitType.Created : CommitType.Updated,
                    Created = DateTime.Parse(day + "T12:00:00", System.Globalization.CultureInfo.InvariantCulture),
                    CreatedById = author,
                    CreatedByName = author == MaxId ? "Max Power" : author == ErikaId ? "Erika Before" : "Gone"
                };

                commit.Changes.AddRange(changes.Select((x, i) => new Change { CommitId = commit.Id, Name = x.Name, FieldId = x.FieldId, OldValue = x.Old, NewValue = x.New, Ordinal = i }));
                db.Commits.Add(commit);
            }

            string max = MaxId.ToString(), erika = ErikaId.ToString();

            Commit("H-1", "2026-01-01", ErikaId, (ObjectProperty.Assignee, null, null, max), ("Priority", PriorityId, null, "Low"));
            Commit("H-1", "2026-02-01", MaxId, (ObjectProperty.Assignee, null, max, erika));
            Commit("H-1", "2026-03-01", MaxId, ("Priority", PriorityId, "Low", "High"));
            Commit("H-2", "2026-01-01", ErikaId, (ObjectProperty.State, null, null, "Active"));
            Commit("H-2", "2026-02-10", ErikaId, (ObjectProperty.Assignee, null, null, max));
            Commit("H-2", "2026-02-11", ErikaId, (ObjectProperty.State, null, "Active", "Archived"));
            Commit("H-2", "2026-02-12", ErikaId, (ObjectProperty.State, null, "Archived", "Active"));
            Commit("H-4", "2026-01-01", ErikaId, (ObjectProperty.Assignee, null, null, erika), (ObjectProperty.Summary, null, null, "Old"),
                (ObjectProperty.Parent, null, null, ids["X-1"].ToString()), ("Estimate", EstimateId, null, "3"));
            Commit("H-4", "2026-03-05", ErikaId, (ObjectProperty.Summary, null, "Old", "New"), (ObjectProperty.Parent, null, ids["X-1"].ToString(), null), ("Estimate", EstimateId, "3", "5"));
            Commit("H-5", "2026-02-01", ErikaId, (ObjectProperty.Assignee, null, max, null));
            Commit("H-6", "2026-01-01", ErikaId, (ObjectProperty.Assignee, null, null, Guid.NewGuid().ToString()), (ObjectProperty.Parent, null, null, ids["H-1"].ToString()));
            Commit("H-6", "2026-03-01", Guid.NewGuid(), (ObjectProperty.Assignee, null, "deleted", erika), (ObjectProperty.Parent, null, ids["H-1"].ToString(), null));
            Commit("H-3", "2026-02-20", ErikaId, (ObjectProperty.SecurityLevel, null, null, SecretLevelId.ToString()));
            Commit("H-3", "2026-02-21", ErikaId, (ObjectProperty.SecurityLevel, null, SecretLevelId.ToString(), null));

            // H-2 holds a value no change tells of
            db.Values.Add(new Value { ObjectId = ids["H-1"], FieldId = PriorityId, Data = "High" });
            db.Values.Add(new Value { ObjectId = ids["H-2"], FieldId = PriorityId, Data = "High" });
            db.Values.Add(new Value { ObjectId = ids["H-4"], FieldId = EstimateId, Data = "5" });

            db.SaveChanges();
        }
    }
}
