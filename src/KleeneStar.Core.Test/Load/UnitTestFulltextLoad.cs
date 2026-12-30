using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.Load
{
    /// <summary>
    /// Measures the search in all texts (<see cref="ObjectFulltext"/>) with 20,000 objects of 40
    /// classes, long descriptions and 100,000 field values, and fails when it leaves its budget.
    /// </summary>
    /// <remarks>
    /// Opt-in (<c>KLEENESTAR_LOAD=1</c>), because it takes its time. It runs on a real SQLite file
    /// with every migration applied. What it guards is that the values are read without the
    /// objects and the fields they belong to: joined, the description of an object is loaded once
    /// per value, which took nearly 2 GB here.
    /// </remarks>
    [Collection("NonParallelTests")]
    public class UnitTestFulltextLoad(ITestOutputHelper output)
    {
        private const int Objects = 20_000;
        private const int Classes = 40;
        private const int Fields = 10;

        /// <summary>
        /// Tests that a search stays within its budget of time and memory.
        /// </summary>
        [Fact]
        public void SearchStaysWithinBudget()
        {
            Assert.SkipUnless(Environment.GetEnvironmentVariable("KLEENESTAR_LOAD") == "1", "Set KLEENESTAR_LOAD=1 to run the load test.");

            CoreHubFixture.Initialize(nameof(SearchStaysWithinBudget));

            var directory = Path.Combine(Path.GetTempPath(), "kleenestar-load-" + Guid.NewGuid().ToString("N"));
            var previous = ModelHub.DatabaseSettings;

            Directory.CreateDirectory(directory);
            ModelHub.DatabaseSettings = new Model.Settings.DatabaseSettings
            {
                Assembly = "KleeneStar.Model.Sqlite",
                ConnectionString = $"Data Source={Path.Combine(directory, "load.db")}"
            };

            try
            {
                Seed();

                var before = GC.GetTotalAllocatedBytes(true);
                var watch = Stopwatch.StartNew();
                var (ids, _) = ObjectFulltext.Find("number 1999");

                watch.Stop();

                var megabytes = (GC.GetTotalAllocatedBytes(true) - before) / 1048576;

                output.WriteLine($"search: {watch.Elapsed.TotalSeconds:0.00} s, {megabytes} MB");
                Assert.Equal(11, ids.Count);
                Assert.True(watch.Elapsed < TimeSpan.FromSeconds(4), $"The search took {watch.Elapsed.TotalSeconds:0.0} s.");
                Assert.True(megabytes < 1000, $"The search allocated {megabytes} MB.");
            }
            finally
            {
                ModelHub.DatabaseSettings = previous;

                // the pooled connections hold the file until they are let go
                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Writes the objects, each with a value in every other field of its class.
        /// </summary>
        private static void Seed()
        {
            using var db = ModelHub.CreateDbContext();

            Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.Migrate(db.Database);
            db.ChangeTracker.AutoDetectChangesEnabled = false;

            var workspace = new Workspace { Id = Guid.NewGuid(), Key = "LOAD", Name = "Load" };
            var classes = Enumerable.Range(0, Classes)
                .Select(x => new Class { Id = Guid.NewGuid(), Name = "Class" + x, WorkspaceId = workspace.Id })
                .ToList();
            var fields = classes.ToDictionary(x => x.Id, x => Enumerable.Range(0, Fields)
                .Select(i => new Field { Id = Guid.NewGuid(), Name = "Field" + i, ClassId = x.Id, FieldType = FieldType.Text })
                .ToList());
            var description = string.Concat(Enumerable.Repeat("The printer on the third floor stopped working again. ", 150));

            db.Workspaces.Add(workspace);
            db.Classes.AddRange(classes);
            db.Fields.AddRange(fields.Values.SelectMany(x => x));

            for (var index = 0; index < Objects; index++)
            {
                var item = new ObjectEntity(Guid.NewGuid())
                {
                    Key = "LOAD-" + index,
                    Summary = "ticket " + index,
                    Description = description,
                    WorkspaceId = workspace.Id,
                    ClassId = classes[index % Classes].Id
                };

                db.Objects.Add(item);
                db.Values.AddRange(fields[item.ClassId].Where((_, i) => i % 2 == 0)
                    .Select(x => new Value { Id = Guid.NewGuid(), ObjectId = item.Id, FieldId = x.Id, Data = "value number " + index }));
            }

            db.SaveChanges();
        }
    }
}
