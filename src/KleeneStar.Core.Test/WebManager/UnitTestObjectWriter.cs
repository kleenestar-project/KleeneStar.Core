using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Tests of <see cref="ObjectWriter"/> and of the version a commit can be bound to.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestObjectWriter
    {
        private static readonly Guid WorkspaceId = Guid.Parse("3A000000-0000-0000-0000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("3A000000-0000-0000-0000-000000000002");
        private static readonly Guid IdentityId = Guid.Parse("3A000000-0000-0000-0000-000000000003");

        /// <summary>
        /// Seeds a class with a required, a unique, a selection and a workflow field and one
        /// object.
        /// </summary>
        /// <param name="database">The database.</param>
        /// <returns>The object.</returns>
        private static ObjectEntity Seed(string database)
        {
            CoreHubFixture.Initialize(database);

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "OW", Name = "writer" });
                db.Classes.Add(new Class { Id = ClassId, Name = "Incident", WorkspaceId = WorkspaceId });
                db.Fields.AddRange
                (
                    new Field { Id = Guid.NewGuid(), Name = "Cause", ClassId = ClassId, FieldType = FieldType.Text, Required = true },
                    new Field { Id = Guid.NewGuid(), Name = "Number", ClassId = ClassId, FieldType = FieldType.Text, Unique = true },
                    new Field { Id = Guid.NewGuid(), Name = "Severity", ClassId = ClassId, FieldType = FieldType.Selection, Options = ["low", "high"] },
                    new Field { Id = Guid.NewGuid(), Name = "Status", ClassId = ClassId, FieldType = FieldType.Workflow }
                );
                db.Identities.Add(new Identity { Id = IdentityId, Name = "Erika Mustermann", UserName = "erika", Email = "erika@example.com", PasswordHash = "$test$" });
                db.SaveChanges();
            }

            return Create(("Cause", "cable"), ("Number", "1"));
        }

        /// <summary>
        /// Creates an object with field values.
        /// </summary>
        /// <param name="values">The values.</param>
        /// <returns>The object.</returns>
        private static ObjectEntity Create(params (string Name, string Value)[] values)
        {
            return ObjectWriter.Create(CoreHub.ClassManager.GetClass(ClassId), null, Write("Printer", values), IdentityId);
        }

        /// <summary>
        /// Builds a change.
        /// </summary>
        /// <param name="summary">The summary, or <see langword="null"/>.</param>
        /// <param name="values">The values.</param>
        /// <returns>The change.</returns>
        private static ObjectWrite Write(string summary, params (string Name, string Value)[] values)
        {
            return new ObjectWrite { Summary = summary, Values = values.ToDictionary(x => x.Name, x => x.Value) };
        }

        /// <summary>
        /// Returns a stored field value.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="name">The field.</param>
        /// <returns>The value.</returns>
        private static string Value(ObjectEntity @object, string name)
        {
            return CoreHub.ValueManager.GetValue(@object.Id, ClassFields.Active(ClassId).First(x => x.Name == name).Id)?.Data;
        }

        /// <summary>
        /// Creating and changing write the row, the values and one commit each.
        /// </summary>
        [Fact]
        public void CreateAndUpdate()
        {
            var @object = Seed(nameof(UnitTestObjectWriter) + nameof(CreateAndUpdate));

            Assert.Equal(1, CoreHub.CommitManager.GetHeadNumber(@object.Id));
            Assert.Equal("cable", Value(@object, "Cause"));

            var changed = ObjectWriter.Update(@object, Write("Printer on fire", ("severity", "high")), 1, IdentityId);

            Assert.Equal(["Severity", "Summary"], changed.Order());
            Assert.Equal(2, CoreHub.CommitManager.GetHeadNumber(@object.Id));
            Assert.Equal("Printer on fire", CoreHub.ObjectManager.GetObject(@object.Id).Summary);
            Assert.Equal("high", Value(@object, "Severity"));
            Assert.Equal("cable", Value(@object, "Cause"));
        }

        /// <summary>
        /// A change based on an old version is refused and leaves nothing behind.
        /// </summary>
        [Fact]
        public void Update_StaleVersion()
        {
            var @object = Seed(nameof(UnitTestObjectWriter) + nameof(Update_StaleVersion));

            ObjectWriter.Update(@object, Write("First"), 1, IdentityId);

            var conflict = Assert.Throws<ObjectVersionConflictException>(() => ObjectWriter.Update(@object, Write("Second", ("Severity", "low")), 1, IdentityId));

            Assert.Equal((1, 2), (conflict.Expected, conflict.Actual));
            Assert.Equal("First", CoreHub.ObjectManager.GetObject(@object.Id).Summary);
            Assert.Null(Value(@object, "Severity"));
        }

        /// <summary>
        /// A commit written while a version-bound change is open refuses it as a whole: neither
        /// the row nor the values are stored and nobody is told of an update.
        /// </summary>
        [Fact]
        public void Commit_BoundToVersion()
        {
            var @object = Seed(nameof(UnitTestObjectWriter) + nameof(Commit_BoundToVersion));
            var severity = ClassFields.Active(ClassId).First(x => x.Name == "Severity").Id;
            var told = 0;
            var scope = CoreHub.CommitManager.BeginCommit(@object.Id, CommitType.Updated, IdentityId);

            CoreHub.ObjectManager.ObjectUpdated += (_, _) => told++;
            scope.ExpectedNumber = 1;
            CoreHub.ValueManager.Add(new Value { ObjectId = @object.Id, FieldId = severity, Data = "low" });

            var current = CoreHub.ObjectManager.GetObject(@object.Id);

            current.Summary = "Lost";
            CoreHub.ObjectManager.Update(current);

            // somebody else, in another request, is faster
            ModelHub.AddCommit(new Commit { ObjectId = @object.Id, ObjectKey = @object.Key, Type = CommitType.Updated, Created = DateTime.UtcNow, Changes = [new Change { Name = "summary", NewValue = "Kept" }] }, [], []);

            Assert.Throws<ObjectVersionConflictException>(scope.Dispose);
            Assert.Equal("Printer", CoreHub.ObjectManager.GetObject(@object.Id).Summary);
            Assert.Null(Value(@object, "Severity"));
            Assert.Equal(0, told);
        }

        /// <summary>
        /// Values the class does not take are refused before anything is written.
        /// </summary>
        /// <param name="name">The field.</param>
        /// <param name="value">The value.</param>
        [Theory]
        [InlineData("Missing", "x")]
        [InlineData("Cause", "")]
        [InlineData("Severity", "extreme")]
        [InlineData("Number", "2")]
        [InlineData("Status", "Done")]
        public void Update_Refused(string name, string value)
        {
            var @object = Seed(nameof(UnitTestObjectWriter) + nameof(Update_Refused) + name);

            Create(("Cause", "other"), ("Number", "2"));

            Assert.Throws<ObjectWriteException>(() => ObjectWriter.Update(@object, Write("New", (name, value)), 1, IdentityId));
            Assert.Equal("Printer", CoreHub.ObjectManager.GetObject(@object.Id).Summary);
            Assert.Equal(1, CoreHub.CommitManager.GetHeadNumber(@object.Id));
        }

        /// <summary>
        /// A new object needs its summary and its required fields.
        /// </summary>
        [Fact]
        public void Create_Refused()
        {
            Seed(nameof(UnitTestObjectWriter) + nameof(Create_Refused));

            Assert.Throws<ObjectWriteException>(() => Create(("Number", "3")));
            Assert.Throws<ObjectWriteException>(() => ObjectWriter.Create(CoreHub.ClassManager.GetClass(ClassId), null, Write(" ", ("Cause", "x")), IdentityId));
        }

        /// <summary>
        /// A commit written during an MCP activity says so; any other names no origin of that kind.
        /// </summary>
        [Fact]
        public void Commit_NamesItsOrigin()
        {
            var @object = Seed(nameof(UnitTestObjectWriter) + nameof(Commit_NamesItsOrigin));

            using (CoreHub.AuditManager.BeginActivity(AuditOrigin.Mcp, IdentityId, "mcp:update_object"))
            {
                ObjectWriter.Update(@object, Write("By a client"), 1, IdentityId);
            }

            ObjectWriter.Update(@object, Write("By hand"), 2, IdentityId);

            Assert.Equal(AuditOrigin.Mcp, CoreHub.CommitManager.GetCommit(@object.Id, 2).Origin);
            Assert.NotEqual(AuditOrigin.Mcp, CoreHub.CommitManager.GetCommit(@object.Id, 3).Origin);
        }
    }
}
