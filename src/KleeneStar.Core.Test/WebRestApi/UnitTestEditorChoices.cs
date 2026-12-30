using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Tests what an author can choose in the settings of an editor add-on
    /// (<see cref="EditorChoices"/>): what a search finds, what the other settings narrow, and what
    /// is never offered.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestEditorChoices
    {
        private static readonly Guid KnowledgeId = Guid.Parse("ED200000-0000-4000-8000-000000000001");
        private static readonly Guid OperationsId = Guid.Parse("ED200000-0000-4000-8000-000000000002");
        private static readonly Guid PageClassId = Guid.Parse("ED200000-0000-4000-8000-000000000003");
        private static readonly Guid TaskClassId = Guid.Parse("ED200000-0000-4000-8000-000000000004");
        private static readonly Guid OtherTaskClassId = Guid.Parse("ED200000-0000-4000-8000-000000000005");
        private static readonly Guid BaseClassId = Guid.Parse("ED200000-0000-4000-8000-000000000006");
        private static readonly Guid AuthorId = Guid.Parse("ED200000-0000-4000-8000-000000000007");

        /// <summary>
        /// Tests that objects are found by title and by key, whatever the casing, and that the
        /// one a whole key names leads the matches.
        /// </summary>
        [Fact]
        public void ObjectsBySearch()
        {
            Seed(nameof(ObjectsBySearch));

            Assert.Equal(["OP-1"], Objects("PRINTER").Select(x => x.Value));
            Assert.Equal(["KB-1", "KB-12"], Objects("kb-1").Select(x => x.Value));
            Assert.Equal("KB-1 · Handbook", Objects("handbook").Single().Text);
            Assert.Empty(Objects("nothing like that"));
        }

        /// <summary>
        /// Tests that without a search the objects opened last lead, followed by the ones changed
        /// last, each once.
        /// </summary>
        [Fact]
        public void ObjectsWithoutSearch()
        {
            Seed(nameof(ObjectsWithoutSearch));

            Assert.Equal(["OP-1", "KB-12", "KB-3", "KB-1"], Objects(null).Select(x => x.Value));

            CoreHub.ObjectManager.RecordVisit(AuthorId, CoreHub.ObjectManager.GetObjectByKey("KB-1").Id);

            Assert.Equal(["KB-1", "OP-1", "KB-12", "KB-3"], Objects(null, AuthorId).Select(x => x.Value));
        }

        /// <summary>
        /// Tests that only what another page can show is offered as its content: documents and
        /// blog posts, but not the page itself, and neither an issue nor a spreadsheet.
        /// </summary>
        [Fact]
        public void Pages()
        {
            Seed(nameof(Pages));

            Assert.Equal(["KB-12", "KB-1"], EditorChoices.Objects(new EditorChoiceQuery(), Guid.Empty, pages: true).Select(x => x.Value));
            Assert.Equal(["KB-12"], EditorChoices.Objects(new EditorChoiceQuery(Object: "KB-1"), Guid.Empty, pages: true).Select(x => x.Value));
            Assert.Empty(EditorChoices.Objects(new EditorChoiceQuery("printer"), Guid.Empty, pages: true));
        }

        /// <summary>
        /// Tests that what is chosen is named under the value the document holds, whatever is
        /// searched, and not offered a second time; one that does not exist is left out.
        /// </summary>
        [Fact]
        public void ChosenIsNamed()
        {
            Seed(nameof(ChosenIsNamed));

            var found = EditorChoices.Objects(new EditorChoiceQuery("printer", "kb-1"), Guid.Empty);

            Assert.Equal(["kb-1", "OP-1"], found.Select(x => x.Value));
            Assert.Equal("KB-1 · Handbook", found[0].Text);
            Assert.DoesNotContain(EditorChoices.Objects(new EditorChoiceQuery(Value: "kb-1"), Guid.Empty), x => x.Value == "KB-1");
            Assert.Equal(["OP-1"], EditorChoices.Objects(new EditorChoiceQuery("printer", "GONE-1"), Guid.Empty).Select(x => x.Value));
            Assert.Equal(["kb", "OP"], EditorChoices.Workspaces(new EditorChoiceQuery("oper", "kb"), null).Select(x => x.Value));
            Assert.Equal(["TASK"], EditorChoices.Classes(new EditorChoiceQuery("nothing", "TASK"), null).Select(x => x.Value));
            Assert.Equal(["owner"], EditorChoices.Columns(new EditorChoiceQuery("nothing", "owner, Nonsense"), null).Select(x => x.Value));
        }

        /// <summary>
        /// Tests that an object the author may not see is neither found nor named, not even by its
        /// whole key.
        /// </summary>
        [Fact]
        public void HiddenObjects()
        {
            Seed(nameof(HiddenObjects));

            Assert.Empty(Objects("KB-4"));
            Assert.Empty(Objects("secret"));
            Assert.DoesNotContain(EditorChoices.Objects(new EditorChoiceQuery(Value: "KB-4"), Guid.Empty), x => x.Value == "KB-4");
        }

        /// <summary>
        /// Tests that workspaces are found by name and by key, the archived ones last under a
        /// heading of their own.
        /// </summary>
        [Fact]
        public void Workspaces()
        {
            Seed(nameof(Workspaces));

            var all = EditorChoices.Workspaces(new EditorChoiceQuery(), null);

            Assert.Equal(["KB", "OP", "AR"], all.Select(x => x.Value));
            Assert.Equal("Knowledge (KB)", all[0].Text);
            Assert.Equal([true, true, false], all.Select(x => x.Group is null));
            Assert.Equal(["KB"], EditorChoices.Workspaces(new EditorChoiceQuery("know"), null).Select(x => x.Value));
            Assert.Equal(["OP"], EditorChoices.Workspaces(new EditorChoiceQuery("op"), null).Select(x => x.Value));
        }

        /// <summary>
        /// Tests that classes are offered once per name and follow the workspace and the kind of
        /// the filter.
        /// </summary>
        [Fact]
        public void Classes()
        {
            Seed(nameof(Classes));

            Assert.Equal(["Item", "Page", "Task"], EditorChoices.Classes(new EditorChoiceQuery(Kind: "any"), null).Select(x => x.Value));
            Assert.Equal(["Task"], EditorChoices.Classes(new EditorChoiceQuery(Workspace: "op"), null).Select(x => x.Value));
            Assert.Equal(["Page"], EditorChoices.Classes(new EditorChoiceQuery(Kind: "document"), null).Select(x => x.Value));
            Assert.Equal(["Task"], EditorChoices.Classes(new EditorChoiceQuery("AS"), null).Select(x => x.Value));
            Assert.Empty(EditorChoices.Classes(new EditorChoiceQuery(Workspace: "GONE"), null));
        }

        /// <summary>
        /// Tests that the columns are the properties and the fields of the selected classes,
        /// inherited ones included, under the names a list understands.
        /// </summary>
        [Fact]
        public void Columns()
        {
            Seed(nameof(Columns));

            string[] properties = ["Key", "Class", "Workspace", "Assignee", "Creator", "Created", "Updated", "State"];

            // the password, the field named like a property and the deprecated one are missing
            Assert.Equal([.. properties, "Cost Center", "Owner"], ColumnsOf(new EditorChoiceQuery(Class: "page")));
            Assert.Equal([.. properties, "Cost Center", "Owner"], ColumnsOf(new EditorChoiceQuery(Kind: "document")));
            Assert.Equal([.. properties, "Effort", "PlannedActual"], ColumnsOf(new EditorChoiceQuery(Workspace: "OP")));
            Assert.Equal(["Owner"], ColumnsOf(new EditorChoiceQuery("OWN")));

            // a class may call an inherited field differently; both names find it
            Assert.Equal("Budget line", EditorChoices.Columns(new EditorChoiceQuery("cost", Class: "Page"), null).Single().Text);
            Assert.Equal(["Cost Center"], ColumnsOf(new EditorChoiceQuery("budget", Class: "Page")));

            // whatever is offered is a column the list knows
            var names = string.Join(",", ColumnsOf(new EditorChoiceQuery(Workspace: "OP")).Skip(8));

            Assert.All(new EditorObjectColumns(names, [CoreHub.ObjectManager.GetObjectByKey("OP-1")], null).Columns, x => Assert.False(x.Unknown));
        }

        /// <summary>
        /// Tests that a class whose objects the author may not read is not named, and neither are
        /// its fields. A fixture has no policy registry, so any grant refuses everyone.
        /// </summary>
        [Fact]
        public void RefusedClasses()
        {
            Seed(nameof(RefusedClasses));

            using (var db = CoreHubFixture.CreateDbContext(Database(nameof(RefusedClasses))))
            {
                db.PermissionAssignments.Add(new PermissionAssignment(Guid.NewGuid()) { Scope = PermissionScope.Class, ScopeId = PageClassId.ToString(), IdentityId = AuthorId, Policy = "class_view_policy" });
                db.SaveChanges();
            }

            using var identity = CoreHub.SessionManager.BeginIdentity(AuthorId);

            Assert.Equal(["Item", "Task"], EditorChoices.Classes(new EditorChoiceQuery(Value: "Page"), null).Select(x => x.Value));
            Assert.DoesNotContain("Owner", ColumnsOf(new EditorChoiceQuery()));
            Assert.DoesNotContain(EditorChoices.Objects(new EditorChoiceQuery(), AuthorId), x => x.Value.StartsWith("KB-1", StringComparison.Ordinal));
        }

        /// <summary>
        /// Tests that no more entries are answered than a list shows, and that the search still
        /// finds the others.
        /// </summary>
        [Fact]
        public void Limit()
        {
            Seed(nameof(Limit));

            using (var db = CoreHubFixture.CreateDbContext(Database(nameof(Limit))))
            {
                for (var number = 100; number < 200; number++)
                {
                    db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = "OP-" + number, Summary = "Ticket", Kind = ObjectKind.Issue, WorkspaceId = OperationsId, ClassId = TaskClassId, Created = DateTime.UtcNow, Updated = DateTime.UtcNow });
                }

                db.SaveChanges();
            }

            Assert.Equal(EditorChoices.MaxChoices, Objects(null).Count);
            Assert.Equal(EditorChoices.MaxChoices, Objects("ticket").Count);
            Assert.Equal("OP-1", Objects("op-1")[0].Value);
        }

        /// <summary>
        /// Finds objects.
        /// </summary>
        private static IReadOnlyList<EditorChoice> Objects(string search, Guid identityId = default)
        {
            return EditorChoices.Objects(new EditorChoiceQuery(search), identityId);
        }

        /// <summary>
        /// Finds the names of columns.
        /// </summary>
        private static List<string> ColumnsOf(EditorChoiceQuery query)
        {
            return [.. EditorChoices.Columns(query, null).Select(x => x.Value)];
        }

        /// <summary>
        /// Returns the name of the database of a test. The tests look at all there is, so it is
        /// shared with no test of another class.
        /// </summary>
        private static string Database(string test)
        {
            return nameof(UnitTestEditorChoices) + "." + test;
        }

        /// <summary>
        /// Seeds two workspaces and an archived one with pages, an issue, a spreadsheet and a page
        /// nobody may read.
        /// </summary>
        /// <param name="connection">The name of the test.</param>
        private static void Seed(string connection)
        {
            CoreHubFixture.Initialize(Database(connection));

            using var db = CoreHubFixture.CreateDbContext(Database(connection));

            if (db.Workspaces.Any(x => x.Id == KnowledgeId))
            {
                return;
            }

            var now = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
            var level = new Model.Entities.SecurityLevel { Id = Guid.NewGuid(), Name = "Secret", ClassId = PageClassId };

            db.Identities.Add(new Identity { Id = AuthorId, Name = "Author", UserName = "author", Email = "author@example.test", PasswordHash = "x" });
            db.Workspaces.Add(new Workspace { Id = KnowledgeId, Key = "KB", Name = "Knowledge" });
            db.Workspaces.Add(new Workspace { Id = OperationsId, Key = "OP", Name = "Operations" });
            db.Workspaces.Add(new Workspace { Id = Guid.NewGuid(), Key = "AR", Name = "Archive", State = WorkspaceState.Archived });
            db.Classes.Add(new Model.Entities.Class { Id = BaseClassId, Name = "Item", WorkspaceId = KnowledgeId, AccessModifier = AccessModifier.Public });
            db.Classes.Add(new Model.Entities.Class { Id = PageClassId, Name = "Page", WorkspaceId = KnowledgeId, InheritedId = BaseClassId, Kind = ObjectKind.Document });
            db.Classes.Add(new Model.Entities.Class { Id = TaskClassId, Name = "Task", WorkspaceId = OperationsId });
            db.Classes.Add(new Model.Entities.Class { Id = OtherTaskClassId, Name = "Task", WorkspaceId = KnowledgeId });
            db.SecurityLevels.Add(level);

            Guid Field(string name, FieldType type, Guid classId, bool deprecated = false)
            {
                var field = new Model.Entities.Field { Id = Guid.NewGuid(), Name = name, FieldType = type, ClassId = classId, State = FieldState.Active, Deprecated = deprecated, AccessModifier = AccessModifier.Public };

                db.Fields.Add(field);

                return field.Id;
            }

            void Object(string key, string summary, int day, string kind, Guid workspaceId, Guid classId, Guid? levelId = null, string description = null)
            {
                db.Objects.Add(new ObjectEntity(Guid.NewGuid()) { Key = key, Summary = summary, Description = description, Kind = kind, WorkspaceId = workspaceId, ClassId = classId, SecurityLevelId = levelId, Created = now, Updated = now.AddDays(day) });
            }

            var center = Field("Cost Center", FieldType.Text, BaseClassId);

            db.FieldOverrides.Add(new FieldOverride { ClassId = PageClassId, FieldId = center, Label = "Budget line" });
            Field("Owner", FieldType.Text, PageClassId);
            Field("Secret", FieldType.Password, PageClassId);
            Field("key", FieldType.Text, PageClassId);
            Field("Old", FieldType.Text, PageClassId, deprecated: true);
            Field("Effort", FieldType.Text, TaskClassId);
            Field("Planned, Actual", FieldType.Text, TaskClassId);

            Object("KB-1", "Handbook", 1, ObjectKind.Document, KnowledgeId, PageClassId);
            Object("KB-12", "Release notes", 3, ObjectKind.Blog, KnowledgeId, PageClassId);
            Object("KB-3", "Budget", 2, ObjectKind.Document, KnowledgeId, OtherTaskClassId, description: "{\"sheets\":[{\"name\":\"A\",\"cells\":{}}]}");
            Object("KB-4", "Secret plan", 5, ObjectKind.Document, KnowledgeId, PageClassId, level.Id);
            Object("OP-1", "Printer is broken", 4, ObjectKind.Issue, OperationsId, TaskClassId);

            db.SaveChanges();
        }
    }
}
