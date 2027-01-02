using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Settings;
using Microsoft.EntityFrameworkCore;
using System.Reflection;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using ObjectsApi = global::KleeneStar.Core.WWW.Api._1_.Objects.Index;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests that two objects saved at the same moment cannot both take a unique value, and how
    /// values are compared. It runs on a real SQLite file: the comparison is partly the database's.
    /// </summary>
    [Collection("NonParallelTests")]
    public sealed class UnitTestUniqueValueLock : IDisposable
    {
        private static readonly Guid WorkspaceId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000201");
        private static readonly Guid ClassId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000202");
        private static readonly Guid PlainClassId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000203");
        private static readonly Guid FieldId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000204");
        private static readonly Guid FirstId = Guid.Parse("E5E5E5E5-0000-4000-8000-000000000205");

        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("kleenestar-unique-");
        private readonly DatabaseSettings _previous;

        /// <summary>
        /// Points the model hub at a fresh SQLite file with a class that has a unique field and
        /// one that has none.
        /// </summary>
        public UnitTestUniqueValueLock()
        {
            CoreHubFixture.Initialize(nameof(UnitTestUniqueValueLock));
            _previous = ModelHub.DatabaseSettings;
            ModelHub.DatabaseSettings = new DatabaseSettings
            {
                Assembly = "KleeneStar.Model.Sqlite",
                ConnectionString = $"Data Source={Path.Combine(_directory.FullName, "unique.db")};Pooling=False"
            };

            using var db = ModelHub.CreateDbContext();

            db.Database.Migrate();
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "UNL", Name = "Unique" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Device", WorkspaceId = WorkspaceId });
            db.Classes.Add(new Class { Id = PlainClassId, Name = "Note", WorkspaceId = WorkspaceId });
            db.Fields.Add(new Field { Id = FieldId, Name = "Mark", ClassId = ClassId, FieldType = FieldType.Text, Unique = true, State = FieldState.Active });
            db.Objects.Add(new ObjectEntity(FirstId) { Key = "UNL-1000", Summary = "First", WorkspaceId = WorkspaceId, ClassId = ClassId });
            db.SaveChanges();
        }

        /// <summary>
        /// Restores the settings and removes the files.
        /// </summary>
        public void Dispose()
        {
            ModelHub.DatabaseSettings = _previous;

            try
            {
                _directory.Delete(recursive: true);
            }
            catch (IOException)
            {
                // a file still held by the sqlite runtime is left to the temp folder's cleanup
            }
        }

        /// <summary>
        /// Of several objects created at once with the same unique value exactly one is stored;
        /// the others are refused and leave nothing behind.
        /// </summary>
        [Fact]
        public async Task Create_AtOnceLeavesOneObject()
        {
            const int writers = 6;
            var cancellation = TestContext.Current.CancellationToken;
            var device = CoreHub.ClassManager.GetClass(ClassId);

            for (var round = 0; round < 3; round++)
            {
                var mark = $"M-{round}";
                using var start = new Barrier(writers);

                var outcomes = await Task.WhenAll(Enumerable.Range(0, writers).Select(x => Task.Factory.StartNew(() =>
                {
                    start.SignalAndWait(cancellation);

                    return Record.Exception(() => ObjectWriter.Create(device, null, new ObjectWrite { Summary = $"{mark} {x}", Values = new Dictionary<string, string> { ["Mark"] = mark } }, Guid.Empty));
                }, cancellation, TaskCreationOptions.LongRunning, TaskScheduler.Default)));

                Assert.Single(outcomes, x => x is null);
                Assert.All(outcomes.Where(x => x is not null), x => Assert.IsType<ObjectWriteException>(x));

                using var db = ModelHub.CreateDbContext();

                Assert.Equal(1, db.Values.Count(x => x.FieldId == FieldId && x.Data == mark));
                Assert.Equal(1, db.Objects.Count(x => x.Summary.StartsWith(mark)));
            }
        }

        /// <summary>
        /// The form asks once more when it writes: a value taken since the validation is refused
        /// with the reason, and the lock is free again. Values of a class without a unique field,
        /// and a payload without one, wait for nobody.
        /// </summary>
        [Fact]
        public async Task Form_AsksAgainWhenItWrites()
        {
            var cancellation = TestContext.Current.CancellationToken;
            var payload = new RestApiCrudFormData { ["mark"] = "A-17" };
            var request = SecondFactorFixture.Post(new { }, "POST");
            using var written = new ManualResetEventSlim();
            Task other;

            using (HoldForm(null, payload, request))
            {
                using var unhindered = ObjectWriteRules.HoldUnique(PlainClassId);

                other = Task.Run(() =>
                {
                    using (HoldForm(CoreHub.ObjectManager.GetObject(FirstId), [], request))
                    {
                        written.Set();
                    }
                }, cancellation);

                Assert.Null(unhindered);
                Assert.True(written.Wait(TimeSpan.FromSeconds(10), cancellation), "a write without a unique value waited");

                Store("A-17");
            }

            await other.WaitAsync(TimeSpan.FromSeconds(10), cancellation);

            Assert.Throws<RestApiRefusal>(() => HoldForm(null, payload, request));

            await Task.Run(() => { using (ObjectWriteRules.HoldUnique(ClassId)) { } }, cancellation).WaitAsync(TimeSpan.FromSeconds(10), cancellation);
        }

        /// <summary>
        /// Numbers and dates are the same when they say the same, whatever their spelling.
        /// </summary>
        /// <param name="type">The type of the field.</param>
        /// <param name="stored">The stored value.</param>
        /// <param name="given">The value asked for.</param>
        /// <param name="taken">Whether it is the same one.</param>
        [Theory]
        [InlineData(FieldType.Number, "5", "5.0", true)]
        [InlineData(FieldType.Number, "5.00", "5", true)]
        [InlineData(FieldType.Number, "05", "5", true)]
        [InlineData(FieldType.Number, "1E3", "1000", true)]
        [InlineData(FieldType.Number, "1000", "1e3", true)]
        [InlineData(FieldType.Number, ".5", "0.50", true)]
        [InlineData(FieldType.Number, "-5.0", "-5", true)]
        [InlineData(FieldType.Number, "0.0", "0", true)]
        [InlineData(FieldType.Number, "-5", "5", false)]
        [InlineData(FieldType.Number, "15", "5", false)]
        [InlineData(FieldType.Number, "50", "5", false)]
        [InlineData(FieldType.Number, "1.05", "0.05", false)]
        [InlineData(FieldType.Number, "n/a", "n/a", true)]
        [InlineData(FieldType.Number, "n/a", "5", false)]
        [InlineData(FieldType.Estimate, "8", "8.0", true)]
        [InlineData(FieldType.Rating, "4", "4.0", true)]
        [InlineData(FieldType.Slider, "4", "40", false)]
        [InlineData(FieldType.Date, "2027-03-05T00:00:00.0000000", "2027-03-05", true)]
        [InlineData(FieldType.Date, "2027-03-05", "2027-03-05T00:00:00.0000000", true)]
        [InlineData(FieldType.Date, "2027-03-05T09:30:00.0000000", "2027-03-05", false)]
        [InlineData(FieldType.Date, "2027-03-05", "2027-03-06", false)]
        [InlineData(FieldType.Text, "5", "5.0", false)]
        [InlineData(FieldType.Text, "a", "A", false)]
        public void Value_IsComparedByWhatItSays(FieldType type, string stored, string given, bool taken)
        {
            var field = new Field { Id = FieldId, Name = "Mark", FieldType = type, Unique = true };

            Store(stored);

            Assert.Equal(taken, ObjectWriteRules.IsTaken(field, given, Guid.NewGuid()));
            Assert.False(ObjectWriteRules.IsTaken(field, given, FirstId));
            Assert.Equal(taken, Canonical(field, stored) == Canonical(field, given));
        }

        /// <summary>
        /// Takes the lock as the endpoint of the objects does for a submitted form.
        /// </summary>
        /// <param name="existing">The object that is changed, or <see langword="null"/> for a new one.</param>
        /// <param name="payload">The submitted values.</param>
        /// <param name="request">The request.</param>
        /// <returns>The handle.</returns>
        private static IDisposable HoldForm(ObjectEntity existing, RestApiCrudFormData payload, IRequest request)
        {
            return (IDisposable)Call(typeof(ObjectsApi), "HoldUnique", ClassId, existing, existing is null, payload, request);
        }

        /// <summary>
        /// Returns the form in which the values of a set are compared.
        /// </summary>
        /// <param name="field">The field.</param>
        /// <param name="data">The value.</param>
        /// <returns>The form.</returns>
        private static string Canonical(Field field, string data)
        {
            return (string)Call(typeof(ObjectWriteRules), "Canonical", field, data);
        }

        /// <summary>
        /// Calls an internal method; its exceptions arrive as they are.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <param name="name">The name of the method.</param>
        /// <param name="arguments">The arguments.</param>
        /// <returns>What it returns.</returns>
        private static object Call(Type type, string name, params object[] arguments)
        {
            return type.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, BindingFlags.DoNotWrapExceptions, null, arguments, null);
        }

        /// <summary>
        /// Gives the first object a value.
        /// </summary>
        /// <param name="data">The value.</param>
        private static void Store(string data)
        {
            using var db = ModelHub.CreateDbContext();

            db.Values.Add(new Value { ObjectId = FirstId, FieldId = FieldId, Data = data });
            db.SaveChanges();
        }
    }
}
