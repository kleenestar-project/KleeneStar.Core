using KleeneStar.Core.WebDataImport;
using KleeneStar.Core.WebDataImport.Sources;
using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.Data.Sqlite;
using System.Net;
using System.Text.Json;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests the imports of the workspaces: the sources, the schedule and the runs.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestImportManager
    {
        private static readonly Guid WorkspaceId = Guid.Parse("8D3F4152-3E90-4154-AF74-AE5EBC6D4001");
        private static readonly Guid ClassId = Guid.Parse("8D3F4152-3E90-4154-AF74-AE5EBC6D4002");
        private static readonly Guid CountFieldId = Guid.Parse("8D3F4152-3E90-4154-AF74-AE5EBC6D4003");
        private static readonly Guid AdminId = Guid.Parse("8D3F4152-3E90-4154-AF74-AE5EBC6D4004");
        private static readonly Guid OutsiderId = Guid.Parse("8D3F4152-3E90-4154-AF74-AE5EBC6D4005");

        /// <summary>
        /// Tests quoted fields, doubled quotes, line breaks in a field and the told delimiter.
        /// </summary>
        [Fact]
        public void CsvReadsQuotedFields()
        {
            var data = CsvImportSource.Parse("id;title;note\r\n1;\"A; \"\"b\"\"\";\"x\ny\"\r\n\r\n2;C\r\n", null);

            Assert.Equal(["id", "title", "note"], data.Columns);
            Assert.Equal(2, data.Rows.Count);
            Assert.Equal("A; \"b\"", data.Rows[0]["title"]);
            Assert.Equal("x\ny", data.Rows[0]["note"]);
            Assert.Equal(string.Empty, data.Rows[1]["note"]);
        }

        /// <summary>
        /// Tests that a repeated column name is refused.
        /// </summary>
        [Fact]
        public void CsvRefusesRepeatedColumns()
        {
            Assert.Throws<ImportException>(() => CsvImportSource.Parse("a,A\n1,2", ","));
        }

        /// <summary>
        /// Tests the path to the array, nested members and arrays of values.
        /// </summary>
        [Fact]
        public void JsonFlattensObjects()
        {
            var data = JsonImportSource.Parse("{\"data\":{\"items\":[{\"id\":1,\"owner\":{\"name\":\"m\"},\"tags\":[\"a\",\"b\"],\"gone\":null}]}}", "data.items");

            Assert.Equal(["id", "owner.name", "tags", "gone"], data.Columns);
            Assert.Equal("1", data.Rows[0]["id"]);
            Assert.Equal("m", data.Rows[0]["owner.name"]);
            Assert.Equal("a;b", data.Rows[0]["tags"]);
            Assert.Equal(string.Empty, data.Rows[0]["gone"]);
        }

        /// <summary>
        /// Tests that file names cannot leave the directory and local addresses are told.
        /// </summary>
        [Fact]
        public void SourcesStayInTheirBounds()
        {
            var directory = Path.Combine(Path.GetTempPath(), "kleenestar-import", "A");

            Assert.StartsWith(Path.GetFullPath(directory), ImportContent.Resolve(directory, "a.csv"));
            Assert.Throws<ImportException>(() => ImportContent.Resolve(directory, "../B/a.csv"));
            Assert.Throws<ImportException>(() => ImportContent.Resolve(directory, Path.GetFullPath("a.csv")));
            Assert.True(ImportContent.IsLocal(IPAddress.Parse("127.0.0.1")));
            Assert.True(ImportContent.IsLocal(IPAddress.Parse("::ffff:169.254.169.254")));
            Assert.False(ImportContent.IsLocal(IPAddress.Parse("10.1.2.3")));
        }

        /// <summary>
        /// Tests the query of a configured database, read-only, and the refusal of a workspace
        /// the connection does not name; an address of the host itself is refused too.
        /// </summary>
        [Fact]
        public void DatabaseAndAddressSourcesKeepTheirRules()
        {
            var directory = Directory.CreateTempSubdirectory("kleenestar-import-source-");
            var file = Path.Combine(directory.FullName, "source.db");

            using (var connection = new SqliteConnection($"Data Source={file};Pooling=False"))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "create table t(id integer, name text); insert into t values (1,'a'), (2,null)";
                command.ExecuteNonQuery();
            }

            var options = new ImportOptions();
            options.Connections["crm"] = new ImportConnection { ConnectionString = $"Data Source={file};Pooling=False", Workspaces = "IMP" };

            ImportSourceContext Context(string key, Dictionary<string, string> values) => new()
            {
                Values = values,
                Workspace = new Workspace { Key = key },
                Options = options,
                Directory = directory.FullName
            };

            var query = new Dictionary<string, string> { ["connection"] = "crm", ["query"] = "select id, name from t order by id" };
            var data = new DatabaseImportSource().Read(Context("IMP", query));

            Assert.Equal(["id", "name"], data.Columns);
            Assert.Equal(string.Empty, data.Rows[1]["name"]);
            Assert.Throws<ImportException>(() => new DatabaseImportSource().Read(Context("OTHER", query)));
            Assert.Throws<ImportException>(() => new DatabaseImportSource().Read(Context("IMP", new() { ["connection"] = "crm", ["query"] = "delete from t" })));

            var refused = Assert.Throws<ImportException>(() => new CsvImportSource().Read(Context("IMP", new() { ["location"] = "http://127.0.0.1:1/a.csv" })));
            Assert.Equal(ImportMessage.Prefix + "local", refused.Problem.Key);

            directory.Delete(true);
        }

        /// <summary>
        /// Tests that a connection is used only by the workspaces it names.
        /// </summary>
        [Fact]
        public void ConnectionNamesItsWorkspaces()
        {
            Assert.True(new ImportConnection { Workspaces = "a, b" }.Allows("B"));
            Assert.True(new ImportConnection { Workspaces = "*" }.Allows("X"));
            Assert.False(new ImportConnection().Allows("A"));
        }

        /// <summary>
        /// Tests the next run of the schedules.
        /// </summary>
        [Fact]
        public void ScheduleNamesTheNextRun()
        {
            var after = new DateTime(2026, 3, 4, 10, 0, 0, DateTimeKind.Utc); // a Wednesday
            var definition = new ImportDefinition { Schedule = ImportScheduleKind.Interval, IntervalMinutes = 1 };

            Assert.Equal(after.AddMinutes(ImportSchedule.MinimumInterval), ImportSchedule.Next(definition, after, TimeZoneInfo.Utc));

            definition.Schedule = ImportScheduleKind.Daily;
            definition.TimeOfDay = "09:30";
            Assert.Equal(new DateTime(2026, 3, 5, 9, 30, 0), ImportSchedule.Next(definition, after, TimeZoneInfo.Utc));

            definition.Schedule = ImportScheduleKind.Weekly;
            definition.Weekday = DayOfWeek.Monday;
            Assert.Equal(new DateTime(2026, 3, 9, 9, 30, 0), ImportSchedule.Next(definition, after, TimeZoneInfo.Utc));

            definition.Enabled = false;
            Assert.Null(ImportSchedule.Next(definition, after, TimeZoneInfo.Utc));
        }

        /// <summary>
        /// Tests that an import finds an account taken in a unique field that a form stored by
        /// its name, while the import itself stores ids.
        /// </summary>
        [Fact]
        public void RunRefusesAnAccountAFormStoredByName()
        {
            using var store = new Store(nameof(RunRefusesAnAccountAFormStoredByName));
            var present = Guid.NewGuid();

            using (var db = ModelHub.CreateDbContext())
            {
                var field = db.Fields.Single(x => x.Id == CountFieldId);

                field.FieldType = FieldType.User;
                field.Unique = true;
                db.Objects.Add(new Model.Entities.Object(present) { Key = "IMP-900", Summary = "Present", WorkspaceId = WorkspaceId, ClassId = ClassId });
                db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = present, FieldId = CountFieldId, Data = "Outsider" });
                db.SaveChanges();
            }

            var run = CoreHub.ImportManager.Run(store.Import(AdminId, "key,title,count\n1,Taken,outsider\n2,Free,root\n3,Again,root@example.com\n").Id);

            Assert.Equal((3, 1, 2), (run.Read, run.CreatedCount, run.Failed));

            using var check = ModelHub.CreateDbContext();

            Assert.Equal(AdminId.ToString(), Assert.Single(check.Values.Where(x => x.FieldId == CountFieldId && x.ObjectId != present)).Data);
        }

        /// <summary>
        /// Tests that a run creates objects, a second one updates only what changed, and refused
        /// rows leave nothing behind.
        /// </summary>
        [Fact]
        public void RunCreatesThenUpdates()
        {
            using var store = new Store(nameof(RunCreatesThenUpdates));
            var definition = store.Import(AdminId, "key,title,count\n1,First,5\n2,Second,x\n3,,1\n1,Again,2\n");

            var first = CoreHub.ImportManager.Run(definition.Id);

            Assert.Equal(ImportRunStatus.PartiallyFailed, first.Status);
            Assert.Equal((4, 1, 2, 1), (first.Read, first.CreatedCount, first.Failed, first.Skipped));

            using (var db = ModelHub.CreateDbContext())
            {
                var created = Assert.Single(db.Objects.ToList());
                Assert.Equal("First", created.Summary);
                Assert.Equal(AdminId, created.CreatorId);
                Assert.Equal("5", Assert.Single(db.Values.ToList()).Data);
            }

            var unchanged = CoreHub.ImportManager.Run(definition.Id);
            Assert.Equal((0, 0, 1), (unchanged.CreatedCount, unchanged.UpdatedCount, unchanged.Unchanged));

            store.Write("key,title,count\n1,Renamed,7\n");
            var changed = CoreHub.ImportManager.Run(definition.Id);
            Assert.Equal(ImportRunStatus.Succeeded, changed.Status);
            Assert.Equal(1, changed.UpdatedCount);

            using var after = ModelHub.CreateDbContext();
            Assert.Equal("Renamed", Assert.Single(after.Objects.ToList()).Summary);
            Assert.Equal("7", Assert.Single(after.Values.ToList()).Data);
            Assert.Null(after.ImportDefinitions.Single().LockedUntil);
        }

        /// <summary>
        /// Tests that a column missing in the source stops the run instead of emptying values.
        /// </summary>
        [Fact]
        public void RunStopsOnAMissingColumn()
        {
            using var store = new Store(nameof(RunStopsOnAMissingColumn));
            var definition = store.Import(AdminId, "key,title\n1,First\n");

            var run = CoreHub.ImportManager.Run(definition.Id);

            Assert.Equal(ImportRunStatus.Failed, run.Status);
            Assert.Equal(ImportMessage.Prefix + "column", Assert.Single(ImportManager.ReadLog(run.Log)).Key);
        }

        /// <summary>
        /// Tests that an import of an account that does not administer the workspace does not run.
        /// </summary>
        [Fact]
        public void RunNeedsAnAdministratorOfTheWorkspace()
        {
            using var store = new Store(nameof(RunNeedsAnAdministratorOfTheWorkspace));
            var definition = store.Import(OutsiderId, "key,title,count\n1,First,5\n");

            var run = CoreHub.ImportManager.Run(definition.Id);

            Assert.Equal(ImportRunStatus.Failed, run.Status);
            Assert.Equal(ImportMessage.Prefix + "owner", Assert.Single(ImportManager.ReadLog(run.Log)).Key);

            using var db = ModelHub.CreateDbContext();
            Assert.Empty(db.Objects.ToList());
        }

        /// <summary>
        /// A migrated SQLite file with a workspace, a class with a number field and two accounts.
        /// </summary>
        private sealed class Store : IDisposable
        {
            private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("kleenestar-import-");
            private readonly Model.Settings.DatabaseSettings _previous;
            private readonly ImportOptions _options = CoreHub.ImportOptions;

            public Store(string name)
            {
                CoreHubFixture.Initialize(nameof(UnitTestImportManager) + name);
                _previous = ModelHub.DatabaseSettings;
                ModelHub.DatabaseSettings = new Model.Settings.DatabaseSettings
                {
                    Assembly = "KleeneStar.Model.Sqlite",
                    ConnectionString = $"Data Source={Path.Combine(_directory.FullName, "import.db")};Pooling=False"
                };
                CoreHub.ImportOptions = new ImportOptions { Directory = _directory.FullName };

                using var db = ModelHub.CreateDbContext();
                Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.Migrate(db.Database);

                var administrators = new Group { Id = Group.AdministratorsId, Name = "Admin" };
                db.Groups.Add(administrators);
                db.Identities.Add(new Identity { Id = AdminId, Name = "Admin", UserName = "root", Email = "root@example.com", PasswordHash = "x", GroupMemberships = [new IdentityGroupMembership { Group = administrators }] });
                db.Identities.Add(new Identity { Id = OutsiderId, Name = "Outsider", UserName = "outsider", Email = "outsider@example.com", PasswordHash = "x" });
                db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "IMP", Name = "Import" });
                db.Classes.Add(new Class { Id = ClassId, Name = "Item", WorkspaceId = WorkspaceId });
                db.Fields.Add(new Field { Id = CountFieldId, Name = "Count", ClassId = ClassId, FieldType = FieldType.Number, State = FieldState.Active });
                db.SaveChanges();
            }

            public void Write(string csv)
            {
                var directory = ImportManager.DirectoryOf(CoreHub.WorkspaceManager.GetWorkspace(WorkspaceId));

                File.WriteAllText(Path.Combine(directory, "items.csv"), csv);
            }

            public ImportDefinition Import(Guid owner, string csv)
            {
                Write(csv);

                var definition = new ImportDefinition
                {
                    WorkspaceId = WorkspaceId,
                    ClassId = ClassId,
                    Name = "Items",
                    SourceType = "csv",
                    Settings = JsonSerializer.Serialize(new Dictionary<string, string> { ["location"] = "items.csv" }),
                    Mapping = JsonSerializer.Serialize(new Dictionary<string, string> { ["summary"] = "title", ["field:" + CountFieldId] = "count" }),
                    KeyColumn = "key",
                    CreatorId = owner
                };

                CoreHub.ImportManager.AddImport(definition);

                return definition;
            }

            public void Dispose()
            {
                ModelHub.DatabaseSettings = _previous;
                CoreHub.ImportOptions = _options;
                SqliteConnection.ClearAllPools();

                try
                {
                    _directory.Delete(true);
                }
                catch (IOException)
                {
                    // a file still held is left to the temporary directory's cleanup
                }
            }
        }
    }
}
