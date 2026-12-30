using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebEditor;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests the columns of the editor's object list (<see cref="EditorObjectColumns"/>):
    /// properties and fields by name, and what is never given away.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestEditorObjectColumns
    {
        private static readonly Guid WorkspaceId = Guid.Parse("ED180000-0000-4000-8000-000000000001");
        private static readonly Guid BaseClassId = Guid.Parse("ED180000-0000-4000-8000-000000000002");
        private static readonly Guid PageClassId = Guid.Parse("ED180000-0000-4000-8000-000000000003");
        private static readonly Guid OtherClassId = Guid.Parse("ED180000-0000-4000-8000-000000000004");
        private static readonly Guid ReaderId = Guid.Parse("ED180000-0000-4000-8000-000000000005");

        /// <summary>
        /// Tests that a column shows the value of an own or an inherited field, whatever the
        /// casing of its name, and stays empty where the object has none.
        /// </summary>
        [Fact]
        public void FieldValues()
        {
            Seed(nameof(FieldValues));

            var (columns, cells) = Read("owner, Cost Center, notes", "C-1", "C-2");

            Assert.Equal(["Owner", "Cost Center", "Notes"], columns.Select(x => x.Label));
            Assert.All(columns, x => Assert.False(x.Unknown));
            Assert.Equal(["Ada", "4711", "some words"], cells["C-1"].Select(x => x?.Text));
            Assert.Equal([null, "4712", null], cells["C-2"].Select(x => x?.Text));
        }

        /// <summary>
        /// Tests that the properties of an object are columns too, and win over a field of the
        /// same name.
        /// </summary>
        [Fact]
        public void Properties()
        {
            Seed(nameof(Properties));

            var (columns, cells) = Read("Key,class,WORKSPACE,assignee,updated,state", "C-1", "C-2");

            Assert.All(columns, x => Assert.False(x.Unknown));
            Assert.Equal(["C-1", "Page", "Columns", "Reader", null, null], cells["C-1"].Select(x => x?.Text));
            Assert.StartsWith("2026-12-01T08:00:00", cells["C-1"][4].Date);
            Assert.Null(cells["C-2"][3]);
        }

        /// <summary>
        /// Tests that a name no class knows is a column that says so, and that a field of a
        /// class without a listed object is a column without values.
        /// </summary>
        [Fact]
        public void UnknownField()
        {
            Seed(nameof(UnknownField));

            var (columns, cells) = Read("Owner,Nonsense,Elsewhere", "C-1");

            Assert.Equal([false, true, false], columns.Select(x => x.Unknown));
            Assert.Equal("Nonsense", columns[1].Label);
            Assert.Equal(["Ada", null, null], cells["C-1"].Select(x => x?.Text));
        }

        /// <summary>
        /// Tests that a password gives nothing away, not even that there is one.
        /// </summary>
        [Fact]
        public void Password()
        {
            Seed(nameof(Password));

            var (columns, cells) = Read("Secret,Owner", "C-1", "C-2");

            Assert.Equal([false, false], columns.Select(x => x.Unknown));
            Assert.Null(cells["C-1"][0]);
            Assert.Null(cells["C-2"][0]);
            Assert.Equal("Ada", cells["C-1"][1].Text);
        }

        /// <summary>
        /// Tests that a reference names the objects the reader may read and is silent about the
        /// others.
        /// </summary>
        [Fact]
        public void References()
        {
            Seed(nameof(References));
            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);

            var (_, cells) = Read("Parts", "C-1", "C-2");

            Assert.Equal([new EditorObjectLink("C-2", "Page C-2", "/C-2")], cells["C-1"][0].Links);
            Assert.Null(cells["C-2"][0]);
        }

        /// <summary>
        /// Tests that the fields of a class whose values the reader may not read stay empty.
        /// A fixture has no policy registry, so any grant refuses everyone.
        /// </summary>
        [Fact]
        public void RefusedValues()
        {
            Seed(nameof(RefusedValues));

            var objects = Objects("C-1");

            using (var db = CoreHubFixture.CreateDbContext(nameof(RefusedValues)))
            {
                db.PermissionAssignments.Add(new PermissionAssignment(Guid.NewGuid()) { Scope = PermissionScope.Class, ScopeId = PageClassId.ToString(), IdentityId = ReaderId, Policy = "class_view_policy" });
                db.SaveChanges();
            }

            using var identity = CoreHub.SessionManager.BeginIdentity(ReaderId);
            var columns = new EditorObjectColumns("Owner,Key", objects, null);

            Assert.Equal([null, "C-1"], columns.CellsOf(new EditorObjectItem(objects[0], null)).Select(x => x?.Text));
        }

        /// <summary>
        /// Tests that no more columns than a table can show are read, and each only once.
        /// </summary>
        [Fact]
        public void Limits()
        {
            Seed(nameof(Limits));

            Assert.Equal(["Owner", "key"], Read("Owner, owner ,;, key", "C-1").Columns.Select(x => x.Name));
            Assert.Equal(EditorObjectColumns.MaxColumns, Read(string.Join(",", Enumerable.Range(1, 40)), "C-1").Columns.Count);
            Assert.Empty(Read("", "C-1").Columns);
        }

        /// <summary>
        /// Reads the columns of objects.
        /// </summary>
        private static (IReadOnlyList<EditorObjectColumn> Columns, Dictionary<string, IReadOnlyList<EditorObjectCell>> Cells) Read(string names, params string[] keys)
        {
            var objects = Objects(keys);
            // a fixture has no sitemap to build page addresses from
            var columns = new EditorObjectColumns(names, objects, null, x => "/" + x.Key);

            return (columns.Columns, objects.ToDictionary(x => x.Key, x => columns.CellsOf(new EditorObjectItem(x, null))));
        }

        /// <summary>
        /// Reads objects by their keys.
        /// </summary>
        private static List<ObjectEntity> Objects(params string[] keys)
        {
            return [.. CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>().Where(x => keys.Contains(x.Key))).OrderBy(x => x.Key)];
        }

        /// <summary>
        /// Seeds two pages of a class with an inherited field, and a page nobody may read.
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

            var now = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
            var level = new Model.Entities.SecurityLevel { Id = Guid.NewGuid(), Name = "Secret", ClassId = PageClassId };

            db.Identities.Add(new Identity { Id = ReaderId, Name = "Reader", UserName = "reader", Email = "reader@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "C", Name = "Columns" });
            db.Classes.Add(new Model.Entities.Class { Id = BaseClassId, Name = "Item", WorkspaceId = WorkspaceId, AccessModifier = AccessModifier.Public });
            db.Classes.Add(new Model.Entities.Class { Id = PageClassId, Name = "Page", WorkspaceId = WorkspaceId, InheritedId = BaseClassId, Kind = ObjectKind.Document });
            db.Classes.Add(new Model.Entities.Class { Id = OtherClassId, Name = "Other", WorkspaceId = WorkspaceId });
            db.SecurityLevels.Add(level);

            Guid Field(string name, FieldType type, Guid classId)
            {
                var field = new Model.Entities.Field { Id = Guid.NewGuid(), Name = name, FieldType = type, ClassId = classId, State = FieldState.Active, AccessModifier = AccessModifier.Public };

                db.Fields.Add(field);

                return field.Id;
            }

            Guid Object(string key, Guid? assigneeId = null, Guid? levelId = null)
            {
                var id = Guid.NewGuid();

                db.Objects.Add(new ObjectEntity(id) { Key = key, Summary = "Page " + key, Kind = ObjectKind.Document, WorkspaceId = WorkspaceId, ClassId = PageClassId, AssigneeId = assigneeId, SecurityLevelId = levelId, Created = now, Updated = now });

                return id;
            }

            void Value(Guid objectId, Guid fieldId, string data)
            {
                db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = objectId, FieldId = fieldId, Data = data });
            }

            var center = Field("Cost Center", FieldType.Text, BaseClassId);
            var owner = Field("Owner", FieldType.Text, PageClassId);
            var notes = Field("Notes", FieldType.RichText, PageClassId);
            var secret = Field("Secret", FieldType.Password, PageClassId);
            var parts = Field("Parts", FieldType.Reference, PageClassId);
            var key = Field("Key", FieldType.Text, PageClassId);

            Field("Elsewhere", FieldType.Text, OtherClassId);

            var first = Object("C-1", ReaderId);
            var second = Object("C-2");
            var hidden = Object("C-3", levelId: level.Id);

            Value(first, center, "4711");
            Value(second, center, "4712");
            Value(first, owner, "Ada");
            Value(first, notes, EditorState.FromText("some words"));
            Value(first, secret, "s3cret");
            Value(first, key, "a field named like a property");
            Value(first, parts, $"{hidden};{second}");
            Value(second, parts, hidden.ToString());

            db.SaveChanges();
        }
    }
}
