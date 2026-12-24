using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System.Diagnostics;
using WebExpress.WebApp.WebRelation;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.Load
{
    /// <summary>
    /// Measures the WQL predicates over relations (<c>kleenestar.relation.md</c>) at the size of a
    /// large installation - 20,000 relations and a chain of 1,000 steps - and fails when one of
    /// them leaves its budget.
    /// </summary>
    /// <remarks>
    /// Opt-in (<c>KLEENESTAR_LOAD=1</c>) like <see cref="UnitTestLoad"/>, on a real SQLite file with
    /// every migration applied - the in-memory provider has no indexes.
    /// </remarks>
    [Collection("NonParallelTests")]
    public class UnitTestRelationLoad(ITestOutputHelper output)
    {
        private const int Ring = 20_000;
        private const int Steps = 1_000;
        private static readonly Guid WorkspaceId = Guid.Parse("10AD0000-0000-4000-8000-0000000D0001");
        private static readonly Guid ClassId = Guid.Parse("10AD0000-0000-4000-8000-0000000D0002");

        /// <summary>
        /// Asks a statement and reports its time.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The number of objects it finds.</param>
        /// <param name="budget">The time it may take.</param>
        private void Measure(string wql, int expected, TimeSpan budget)
        {
            var watch = Stopwatch.StartNew();
            var statement = WqlWithin.CreateParser<ObjectEntity>().Parse(wql);

            Assert.False(statement.HasErrors, statement.Error?.Message);

            var count = CoreHub.ObjectManager.GetObjectIds(statement.ToQuery(WqlQueryMode.Translatable)).Count();

            watch.Stop();
            output.WriteLine($"{wql}: {watch.Elapsed.TotalMilliseconds:0} ms (budget {budget.TotalMilliseconds:0} ms)");

            Assert.Equal(expected, count);
            Assert.True(watch.Elapsed < budget, $"{wql} took {watch.Elapsed.TotalMilliseconds:0} ms, more than {budget.TotalMilliseconds:0} ms.");
        }

        /// <summary>
        /// The predicates on a large graph of relations.
        /// </summary>
        [Fact]
        public void RelationsAtTargetSize_StayWithinBudget()
        {
            Assert.SkipUnless(Environment.GetEnvironmentVariable("KLEENESTAR_LOAD") == "1", "Set KLEENESTAR_LOAD=1 to run the load test.");

            // arrange
            CoreHubFixture.Initialize(nameof(RelationsAtTargetSize_StayWithinBudget));

            var directory = Directory.CreateTempSubdirectory("kleenestar-load-");
            var previous = ModelHub.DatabaseSettings;

            ModelHub.DatabaseSettings = new Model.Settings.DatabaseSettings
            {
                Assembly = "KleeneStar.Model.Sqlite",
                ConnectionString = $"Data Source={Path.Combine(directory.FullName, "load.db")}"
            };

            try
            {
                Seed();

                // act and validation
                Measure("linkedTo(\"XLR-5\")", 2, TimeSpan.FromSeconds(2));
                Measure("hasLink()", Ring + Steps + 1, TimeSpan.FromSeconds(10));
                Measure("hasLink(\"load-chain\")", Steps + 1, TimeSpan.FromSeconds(5));
                Measure("not hasLink()", 0, TimeSpan.FromSeconds(10));
                Measure("linkedWith(Summary = \"ring\", \"load-ring\", \"incoming\")", Ring, TimeSpan.FromSeconds(15));
                Measure("linkedChain(\"XLC-0\", \"load-chain\", \"incoming\")", Steps, TimeSpan.FromSeconds(15));
            }
            finally
            {
                ModelHub.DatabaseSettings = previous;
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Seeds a ring of relations, which links every object of it, and one long chain.
        /// </summary>
        private static void Seed()
        {
            using var db = ModelHub.CreateDbContext();

            Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.Migrate(db.Database);

            db.ChangeTracker.AutoDetectChangesEnabled = false;
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "XLR", Name = "Relation load" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Node", WorkspaceId = WorkspaceId });
            db.ObjectRelationTypes.Add(new ObjectRelationType { Id = Guid.NewGuid(), Key = "load-ring", Label = "next", InverseLabel = "previous" });
            db.ObjectRelationTypes.Add(new ObjectRelationType { Id = Guid.NewGuid(), Key = "load-chain", Label = "next", InverseLabel = "previous" });

            Guid[] add(string key, string summary, int count)
            {
                var ids = Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).ToArray();

                db.Objects.AddRange(ids.Select((x, i) => new ObjectEntity(x) { Key = $"{key}-{i}", Summary = summary, WorkspaceId = WorkspaceId, ClassId = ClassId }));

                return ids;
            }

            void relate(string type, Guid source, Guid target)
            {
                db.ObjectRelations.Add(new ObjectRelation { Id = Guid.NewGuid(), System = RelationSystem.Object, TypeKey = type, SourceObjectId = source, TargetObjectId = target });
            }

            var ring = add("XLR", "ring", Ring);
            var chain = add("XLC", "chain", Steps + 1);

            for (var i = 0; i < Ring; i++)
            {
                relate("load-ring", ring[i], ring[(i + 1) % Ring]);
            }

            for (var i = 0; i < Steps; i++)
            {
                relate("load-chain", chain[i], chain[i + 1]);
            }

            db.SaveChanges();
        }
    }
}
