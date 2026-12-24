using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using WebExpress.WebApp.WebRelation;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using SecurityLevelEntity = KleeneStar.Model.Entities.SecurityLevel;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Tests the WQL predicates over the relations of objects (<see cref="WqlRelation"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWqlRelation
    {
        private static readonly Guid WorkspaceId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C3001");
        private static readonly Guid TaskClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C3002");
        private static readonly Guid ServerClassId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C3003");
        private static readonly Guid ReaderId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C3011");
        private static readonly Guid SecretLevelId = Guid.Parse("7C2E3041-2D8F-4043-9E63-9F4DAB5C3021");

        /// <summary>
        /// Tests what the predicates select, in memory and in the store alike.
        /// </summary>
        /// <remarks>
        /// The relations: R-1 blocks R-2 blocks R-3 blocks R-1 (a circle), R-3 blocks S-1 (a
        /// server), R-4 is similar to R-1, R-5 blocked R-1 once (obsolete), R-6 points at an
        /// address, R-7 blocks the secret X-1, which blocks R-8. R-2 blocks R-3 is confirmed.
        /// </remarks>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the matches, blank for none.</param>
        [Theory]
        [InlineData("linkedTo(\"R-1\")", "R-2 R-3 R-4")]
        [InlineData("LINKEDTO('r-1')", "R-2 R-3 R-4")]
        [InlineData("linkedTo(\"R-1\", \"blocks\")", "R-2 R-3")]
        [InlineData("linkedTo(\"R-1\", \"BLOCKS\", \"Incoming\")", "R-2")]
        [InlineData("linkedTo(\"R-1\", \"blocks\", \"outgoing\")", "R-3")]
        [InlineData("linkedTo(\"R-1\", null, \"incoming\")", "R-2 R-4")]
        [InlineData("linkedTo(\"R-1\", null, \"outgoing\")", "R-3 R-4")]
        [InlineData("linkedTo(\"R-4\", null, \"outgoing\")", "R-1")]
        [InlineData("linkedTo(\"R-1\", \"similar\", \"incoming\")", "R-4")]
        [InlineData("linkedTo(\"R-4\", \"similar\", \"incoming\")", "R-1")]
        [InlineData("linkedTo(\"R-5\")", "")]
        [InlineData("linkedTo(\"NOPE-1\")", "")]
        [InlineData("linkedTo(\"X-1\")", "")]
        [InlineData("linkedTo(\"R-1\") and Summary ~ \"R\" and not linkedTo(\"R-4\")", "R-2 R-3 R-4")]
        [InlineData("hasLink()", "R-1 R-2 R-3 R-4 S-1")]
        [InlineData("not hasLink()", "R-5 R-6 R-7 R-8")]
        [InlineData("hasLink(\"similar\")", "R-1 R-4")]
        [InlineData("hasLink(\"blocks\", \"outgoing\")", "R-1 R-2 R-3")]
        [InlineData("hasLink(\"blocks\", \"incoming\")", "R-1 R-2 R-3 S-1")]
        [InlineData("hasLink(null, \"incoming\")", "R-1 R-2 R-3 R-4 S-1")]
        [InlineData("linkedWith(Key = \"R-1\", null, \"incoming\")", "R-2 R-4")]
        [InlineData("linkedWith(Class.Name = \"Server\")", "R-3")]
        [InlineData("linkedWith(Class.Name = \"Server\", \"blocks\", \"incoming\")", "")]
        [InlineData("linkedWith('Class.Name = \"Server\"', \"blocks\", \"outgoing\")", "R-3")]
        [InlineData("linkedWith(Key in (\"R-2\", \"R-4\") and not Key = \"R-2\")", "R-1")]
        [InlineData("linkedWith(linkedWith(Key = \"S-1\"))", "R-1 R-2 S-1")]
        [InlineData("linkedWith('linkedTo(\"S-1\")')", "R-1 R-2 S-1")]
        [InlineData("linkedWith(Key = \"X-1\")", "")]
        [InlineData("linkedChain(\"R-1\", \"blocks\", \"incoming\")", "R-2 R-3 S-1")]
        [InlineData("linkedChain(\"S-1\", \"blocks\", \"outgoing\")", "R-1 R-2 R-3")]
        [InlineData("linkedChain(\"S-1\", \"blocks\", \"incoming\")", "")]
        [InlineData("linkedChain(\"R-7\", \"blocks\", \"incoming\")", "")]
        public void Filter(string wql, string expected)
        {
            // arrange
            var connection = $"{nameof(UnitTestWqlRelation)}.{nameof(Filter)}.{wql}";
            Seed(connection);
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);

            // act
            var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);
            Assert.False(statement.HasErrors, statement.Error?.Message);
            var stored = CoreHub.ObjectManager.GetObjects(statement.ToQuery(WqlQueryMode.Translatable)).Select(x => x.Key).Order().ToList();
            var all = CoreHub.ObjectManager.GetObjects(new WebExpress.WebIndex.Queries.Query<ObjectEntity>()).ToList();
            var inMemory = WqlFilter.Apply(wql, all).Select(x => x.Key).Order().ToList();

            // validation
            Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), stored);
            Assert.Equal(stored, inMemory);
        }

        /// <summary>
        /// Tests that a relation stored with another spelling of its type is found and counted
        /// by the type, in the memory of the tests and on a migrated SQLite file, and that the
        /// manager stores the registered spelling.
        /// </summary>
        /// <param name="sqlite">Whether the test runs on SQLite.</param>
        /// <param name="key">The registered key; SQLite lowers no umlaut.</param>
        [Theory]
        [InlineData(false, "Same-Case")]
        [InlineData(true, "Same-Case")]
        [InlineData(false, "Ähnlich-Case")]
        [InlineData(true, "Ähnlich-Case")]
        public void TypeIgnoresCaseOfStoredKey(bool sqlite, string key)
        {
            // arrange
            CoreHubFixture.Initialize(nameof(TypeIgnoresCaseOfStoredKey) + key);
            var previous = ModelHub.DatabaseSettings;
            var directory = Directory.CreateTempSubdirectory("kleenestar-relation-");

            try
            {
                if (sqlite)
                {
                    ModelHub.DatabaseSettings = new Model.Settings.DatabaseSettings
                    {
                        Assembly = "KleeneStar.Model.Sqlite",
                        ConnectionString = $"Data Source={Path.Combine(directory.FullName, "relation.db")};Pooling=False"
                    };
                }

                var ids = Enumerable.Range(0, 3).Select(_ => Guid.NewGuid()).ToArray();

                using (var db = ModelHub.CreateDbContext())
                {
                    if (sqlite)
                    {
                        Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.Migrate(db.Database);
                    }

                    db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "R", Name = "Relations" });
                    db.Classes.Add(new Class { Id = TaskClassId, Name = "Task", WorkspaceId = WorkspaceId });
                    db.Objects.AddRange(ids.Select((x, i) => new ObjectEntity(x) { Key = $"R-{i}", Summary = "r", WorkspaceId = WorkspaceId, ClassId = TaskClassId }));
                    db.ObjectRelationTypes.Add(new ObjectRelationType { Id = Guid.NewGuid(), Key = key, Label = "a", InverseLabel = "a" });

                    // as earlier versions stored what a request spelled
                    db.ObjectRelations.Add(new ObjectRelation { Id = Guid.NewGuid(), System = RelationSystem.Object.ToUpperInvariant(), TypeKey = key.ToUpperInvariant(), SourceObjectId = ids[0], TargetObjectId = ids[1] });
                    db.SaveChanges();
                }

                var added = new ObjectRelation { Id = Guid.NewGuid(), System = RelationSystem.Object.ToUpperInvariant(), TypeKey = key.ToLowerInvariant(), SourceObjectId = ids[1], TargetObjectId = ids[2] };
                string[] ask(string wql) => [.. CoreHub.ObjectManager.GetObjects(WqlWithin.CreateParser<ObjectEntity>().Parse(wql).ToQuery(WqlQueryMode.Translatable)).Select(x => x.Key).Order()];

                // act
                CoreHub.ObjectRelationManager.Add(added);
                var stored = CoreHub.ObjectRelationManager.GetRelation(added.Id);
                stored.TypeKey = key.ToUpperInvariant();
                CoreHub.ObjectRelationManager.Update(stored);
                var updated = CoreHub.ObjectRelationManager.GetRelation(added.Id);

                // validation
                Assert.Equal(key, added.TypeKey);
                Assert.Equal(key, updated.TypeKey);
                Assert.Equal(RelationSystem.Object, updated.System);
                Assert.Equal(2, CoreHub.ObjectRelationManager.GetUsage(key));
                Assert.Equal(["R-0", "R-2"], ask($"linkedTo(\"R-1\", \"{key.ToLowerInvariant()}\")"));
                Assert.Equal(["R-0", "R-1", "R-2"], ask($"hasLink(\"{key.ToLowerInvariant()}\")"));
            }
            finally
            {
                ModelHub.DatabaseSettings = previous;
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Tests that the ids a predicate binds never tell of a relation to an object the reader
        /// may not read, while a reader without restriction finds it.
        /// </summary>
        [Fact]
        public void HiddenEndRevealsNothing()
        {
            // arrange
            Seed(nameof(HiddenEndRevealsNothing));
            const string wql = "Key = \"R-7\" and hasLink()";
            var parser = WqlWithin.CreateParser<ObjectEntity>();

            // act
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
            var narrowed = CoreHub.ObjectManager.GetObjects(parser.Parse(wql).ToQuery(WqlQueryMode.Translatable)).ToList();
            List<string> unrestricted;

            using (CoreHub.SecurityLevelManager.BeginUnrestricted())
            {
                unrestricted = [.. CoreHub.ObjectManager.GetObjects(parser.Parse("linkedChain(\"R-7\", \"blocks\", \"incoming\")").ToQuery(WqlQueryMode.Translatable)).Select(x => x.Key).Order()];
            }

            // validation
            Assert.Empty(narrowed);
            Assert.Equal(["R-8", "X-1"], unrestricted);
        }

        /// <summary>
        /// Tests that a call that names nothing known is refused with a reason of its own.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="reason">The last part of the message key, or null for a reason of the parser.</param>
        /// <param name="value">The value the message names, or null.</param>
        [Theory]
        [InlineData("linkedTo()", "arguments", null)]
        [InlineData("linkedTo(12)", "arguments", null)]
        [InlineData("linkedTo(\"R-1\", \"blocks\", \"incoming\", \"x\")", "arguments", null)]
        [InlineData("linkedTo(\"R-1\", \"blokcs\")", "type", "blokcs")]
        [InlineData("linkedTo(\"R-1\", \"web\")", "type", "web")]
        [InlineData("hasLink(\"blocks\", \"up\")", "direction", "up")]
        [InlineData("linkedChain(\"R-1\")", "arguments", null)]
        [InlineData("linkedWith()", "arguments", null)]
        [InlineData("linkedWith(\"\")", "condition", null)]
        [InlineData("linkedWith(\"Key = 'R-1' order by Key\")", "condition", null)]
        [InlineData("linkedWith(\"linkedTo('R-1', 'blokcs')\")", "type", "blokcs")]
        [InlineData("linkedWith(\"Missing = 1\")", null, null)]
        [InlineData("linkedWith(Missing = 1)", null, null)]
        public void Refused(string wql, string reason, string value)
        {
            // arrange
            Seed($"{nameof(UnitTestWqlRelation)}.{nameof(Refused)}.{wql}");

            // act
            var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
            Assert.False(WqlFilter.TryValidate<ObjectEntity>(wql, out _));

            if (reason is not null)
            {
                Assert.Equal($"kleenestar.core:wql.relation.{reason}", statement.Error.Message);
            }

            if (value is not null)
            {
                Assert.Equal([value], statement.Error.Arguments);
            }
        }

        /// <summary>
        /// Tests that queries written as texts within each other end at a depth.
        /// </summary>
        [Fact]
        public void NestedTextsAreLimited()
        {
            // arrange
            Seed(nameof(NestedTextsAreLimited));
            string nest(int levels) => Enumerable.Range(0, levels).Aggregate("Key = 'S-1'", (x, _) => $"linkedWith('{x.Replace("'", "''")}')");

            // act
            var parser = WqlWithin.CreateParser<ObjectEntity>();

            // validation
            Assert.False(parser.Parse(nest(3)).HasErrors);
            Assert.Equal("kleenestar.core:wql.relation.depth", parser.Parse(nest(4)).Error?.Message);
            Assert.False(parser.Parse(nest(3)).HasErrors);
        }

        /// <summary>
        /// Tests that a condition holding ids read from the database is told from one that may
        /// be kept, so no caller caches the former.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">Whether it holds ids.</param>
        [Theory]
        [InlineData("Summary ~ \"a\"", false)]
        [InlineData("Summary ~ \"a\" and not (Key = \"R-1\" or Key = \"R-2\")", false)]
        [InlineData("linkedTo(\"R-1\")", true)]
        [InlineData("Summary ~ \"a\" and not (Key = \"R-1\" or hasLink())", true)]
        [InlineData("within(\"R-1\")", true)]
        [InlineData("linkedTo(\"R-1\", \"blokcs\")", true)]
        public void Bound(string wql, bool expected)
        {
            // arrange
            Seed($"{nameof(UnitTestWqlRelation)}.{nameof(Bound)}.{wql}");

            // act
            WqlFilter.Compile<ObjectEntity>(wql, out var bound);

            // validation
            Assert.Equal(expected, bound);
        }

        /// <summary>
        /// Tests the values a prompt offers for the arguments.
        /// </summary>
        /// <param name="predicate">The predicate.</param>
        /// <param name="index">The position of the argument.</param>
        /// <param name="expected">The values, blank for none.</param>
        [Theory]
        [InlineData("linkedto", 0, "")]
        [InlineData("linkedto", 1, "blocks similar")]
        [InlineData("linkedWith", 2, "incoming outgoing")]
        [InlineData("hasLink", 0, "blocks similar")]
        [InlineData("hasLink", 1, "incoming outgoing")]
        [InlineData("hasLink", 2, "")]
        [InlineData("within", 1, "")]
        public void Suggest(string predicate, int index, string expected)
        {
            // arrange
            Seed($"{nameof(UnitTestWqlRelation)}.{nameof(Suggest)}.{predicate}.{index}");

            // act
            var values = WqlRelation.Suggest(predicate, index).Order();

            // validation
            Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), values);
        }

        /// <summary>
        /// Tests that no field takes the name of a predicate.
        /// </summary>
        [Fact]
        public void NamesAreReserved()
        {
            Assert.All(WqlRelation.Predicates, x => Assert.Null(ObjectFieldAttributes.NameOf(x.Name)));
        }

        /// <summary>
        /// Seeds the objects and relations described at <see cref="Filter"/>, and a reader who
        /// is not cleared for the level of X-1.
        /// </summary>
        /// <param name="connection">The database.</param>
        private static void Seed(string connection)
        {
            CoreHubFixture.Initialize(connection);

            using var db = CoreHubFixture.CreateDbContext(connection);

            if (db.Workspaces.Any(x => x.Id == WorkspaceId))
            {
                return;
            }

            db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", UserName = "reader", Email = "reader@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "R", Name = "Relations" });
            db.Classes.Add(new Class { Id = TaskClassId, Name = "Task", WorkspaceId = WorkspaceId });
            db.Classes.Add(new Class { Id = ServerClassId, Name = "Server", WorkspaceId = WorkspaceId });

            // a level that names no group is closed to everyone
            db.SecurityLevels.Add(new SecurityLevelEntity { Id = SecretLevelId, Name = "Secret", ClassId = TaskClassId });

            foreach (var type in db.ObjectRelationTypes.ToList())
            {
                db.ObjectRelationTypes.Remove(type);
            }

            db.ObjectRelationTypes.AddRange
            (
                new ObjectRelationType { Id = Guid.NewGuid(), Key = "blocks", Label = "blocks", InverseLabel = "is blocked by" },
                new ObjectRelationType { Id = Guid.NewGuid(), Key = "similar", Label = "similar to", InverseLabel = "similar to", Symmetric = true },
                new ObjectRelationType { Id = Guid.NewGuid(), Key = "web", Label = "page", InverseLabel = "page", System = RelationSystem.Web }
            );

            var ids = new Dictionary<string, Guid>();

            foreach (var key in new[] { "R-1", "R-2", "R-3", "R-4", "R-5", "R-6", "R-7", "R-8", "S-1", "X-1" })
            {
                ids[key] = Guid.NewGuid();
                db.Objects.Add(new ObjectEntity
                {
                    Id = ids[key],
                    Key = key,
                    Summary = key,
                    WorkspaceId = WorkspaceId,
                    ClassId = key == "S-1" ? ServerClassId : TaskClassId,
                    SecurityLevelId = key == "X-1" ? SecretLevelId : null
                });
            }

            void Relate(string source, string type, string target, RelationStatus status = RelationStatus.Active)
            {
                db.ObjectRelations.Add(new ObjectRelation
                {
                    Id = Guid.NewGuid(),
                    SourceObjectId = ids[source],
                    TargetObjectId = target is null ? null : ids[target],
                    TargetUri = target is null ? "https://example.test/" : null,
                    System = target is null ? RelationSystem.Web : RelationSystem.Object,
                    TypeKey = type,
                    Status = status
                });
            }

            Relate("R-1", "blocks", "R-2");
            Relate("R-2", "blocks", "R-3", RelationStatus.Confirmed);
            Relate("R-3", "blocks", "R-1");
            Relate("R-3", "blocks", "S-1");
            Relate("R-4", "similar", "R-1");
            Relate("R-5", "blocks", "R-1", RelationStatus.Obsolete);
            Relate("R-6", "web", null);
            Relate("R-7", "blocks", "X-1");
            Relate("X-1", "blocks", "R-8");

            db.SaveChanges();
        }
    }
}
