using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Tests <see cref="ObjectFieldAttributes"/>: the fields of the classes as WQL attributes of
    /// an object, resolved against the stored values.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestObjectFieldAttributes
    {
        private static readonly Guid WorkspaceId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E01");
        private static readonly Guid ClassId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E02");
        private static readonly Guid OtherClassId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E03");

        /// <summary>
        /// The fields of the test classes, by name.
        /// </summary>
        private static readonly (Guid Id, Guid ClassId, string Name, FieldType Type)[] FieldRows =
        [
            (Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E11"), ClassId, "Story Points", FieldType.Number),
            (Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E12"), ClassId, "Severity", FieldType.Selection),
            (Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E13"), ClassId, "Due", FieldType.Date),
            (Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E14"), ClassId, "Done", FieldType.Boolean),
            (Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E15"), ClassId, "Notes", FieldType.RichText),
            (Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E16"), ClassId, "Secret", FieldType.Password),
            (Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E17"), ClassId, "Summary", FieldType.Text),
            (Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E18"), OtherClassId, "Severity", FieldType.Selection)
        ];

        /// <summary>
        /// The objects by key with their stored values by field name; the last object is of
        /// the other class, whose field <c>Severity</c> shares the name.
        /// </summary>
        private static readonly (string Key, Guid ClassId, Dictionary<string, string> Values)[] ObjectRows =
        [
            ("FA-1", ClassId, new() { ["Story Points"] = "5", ["Severity"] = "High", ["Due"] = "2026-03-01T00:00:00", ["Done"] = "true", ["Notes"] = Prose("alpha beta") }),
            ("FA-2", ClassId, new() { ["Story Points"] = "2.5", ["Severity"] = "Low", ["Due"] = "2026-09-01T00:00:00", ["Done"] = "false", ["Notes"] = "gamma" }),
            ("FA-3", ClassId, new() { ["Severity"] = "", ["Secret"] = "hash" }),
            ("FA-4", OtherClassId, new() { ["Severity"] = "high" })
        ];

        /// <summary>
        /// Tests the names a statement writes for fields.
        /// </summary>
        /// <param name="field">The name of the field.</param>
        /// <param name="expected">The name in a statement, or null for none.</param>
        [Theory]
        [InlineData("Story Points", "StoryPoints")]
        [InlineData("Due-date (UTC)", "DuedateUTC")]
        [InlineData("1st Response", "_1stResponse")]
        [InlineData("Größe", "Größe")]
        [InlineData("Summary", null)]
        [InlineData("assignee", null)]
        [InlineData("And", null)]
        [InlineData("within", null)]
        [InlineData("-", null)]
        public void NameOf(string field, string expected)
        {
            // act
            var name = ObjectFieldAttributes.NameOf(field);

            // validation
            Assert.Equal(expected, name);
        }

        /// <summary>
        /// Tests that the attributes are named once per name, typed by the kind of their
        /// fields, and leave out the fields whose values do not compare or whose names a
        /// property carries.
        /// </summary>
        [Fact]
        public void Attributes()
        {
            // act
            var attributes = ObjectFieldAttributes.Of(Fields()).ToDictionary(x => x.Name, x => x.Type);

            // validation
            Assert.Equal(["Done", "Due", "Notes", "Severity", "StoryPoints"], attributes.Keys.Order());
            Assert.Equal(typeof(double?), attributes["StoryPoints"]);
            Assert.Equal(typeof(DateTime?), attributes["Due"]);
            Assert.Equal(typeof(bool?), attributes["Done"]);
            Assert.Equal(typeof(string), attributes["Severity"]);
            Assert.Equal(typeof(string), attributes["Notes"]);
            Assert.All(ObjectFieldAttributes.Of(Fields()), x => Assert.True(ObjectFieldAttributes.IsField(x)));
        }

        /// <summary>
        /// Tests that a statement on fields selects the objects by their stored values, in
        /// memory and in the store alike, an object without a value counting as none.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the matches.</param>
        [Theory]
        [InlineData("StoryPoints > 3", "FA-1")]
        [InlineData("StoryPoints <= 3", "FA-2")]
        [InlineData("StoryPoints is null", "FA-3 FA-4")]
        [InlineData("not StoryPoints > 3", "FA-2 FA-3 FA-4")]
        [InlineData("Severity = \"high\"", "FA-1 FA-4")]
        [InlineData("Severity != \"High\"", "FA-2 FA-3")]
        [InlineData("Severity in (\"Low\", \"Medium\")", "FA-2")]
        [InlineData("Due < \"2026-06-01\"", "FA-1")]
        [InlineData("Done = true", "FA-1")]
        [InlineData("Notes ~ \"beta\"", "FA-1")]
        [InlineData("Severity = \"High\" and summary ~ \"one\"", "FA-1")]
        [InlineData("Severity = \"Low\" or key = \"FA-3\"", "FA-2 FA-3")]
        public void Filter(string wql, string expected)
        {
            // arrange
            var connection = $"{nameof(UnitTestObjectFieldAttributes)}.{nameof(Filter)}.{wql}";
            Seed(connection);
            var parser = new WqlParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(Fields()))
            {
                parser.RegisterAttribute(attribute);
            }

            var statement = parser.Parse(wql);
            using var db = CoreHubFixture.CreateDbContext(connection);
            var objects = db.Objects.ToList();

            // act
            var inMemory = statement.ToQuery().Apply(objects.AsQueryable()).Select(x => x.Key).Order().ToList();
            var stored = statement.ToQuery(WqlQueryMode.Translatable).Apply(db.Objects).Select(x => x.Key).ToList().Order().ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(expected.Split(' '), inMemory);
            Assert.Equal(expected.Split(' '), stored);
        }

        /// <summary>
        /// Tests that an ordering by a field reads the value per object.
        /// </summary>
        [Fact]
        public void Order()
        {
            // arrange
            var connection = $"{nameof(UnitTestObjectFieldAttributes)}.{nameof(Order)}";
            Seed(connection);
            var parser = new WqlParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(Fields()))
            {
                parser.RegisterAttribute(attribute);
            }

            using var db = CoreHubFixture.CreateDbContext(connection);

            // act
            var keys = parser.Parse("StoryPoints is not null order by StoryPoints asc")
                .ToQuery()
                .Apply(db.Objects.ToList().AsQueryable())
                .Select(x => x.Key)
                .ToList();

            // validation
            Assert.Equal(["FA-2", "FA-1"], keys);
        }

        /// <summary>
        /// Tests that a reference compares as the summaries of the objects it names, while the
        /// ids stay what is stored; a reference to several objects meets a condition when one
        /// of them does, in memory and in the store alike.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the matches.</param>
        [Theory]
        [InlineData("Location = \"Shelf 1\"", "RF-1 RF-3")]
        [InlineData("Location = \"shelf 2\"", "RF-2 RF-3")]
        [InlineData("Location ~ \"Shelf\"", "RF-1 RF-2 RF-3")]
        [InlineData("Location in (\"Shelf 2\", \"Cellar\")", "RF-2 RF-3")]
        [InlineData("Location is null", "RF-4 RF-T1 RF-T2")]
        [InlineData("Location = \"Shelf 1\" and key != \"RF-3\"", "RF-1")]
        [InlineData("Location.Summary = \"Shelf 2\"", "RF-2 RF-3")]
        [InlineData("location.key = \"RF-T1\"", "RF-1 RF-3")]
        [InlineData("Location.Room = \"North\"", "RF-1 RF-3")]
        [InlineData("Location.Room != \"North\"", "RF-2 RF-3 RF-4 RF-T1 RF-T2")]
        [InlineData("Location.Description ~ \"metal\"", "RF-1 RF-3")]
        [InlineData("Location.Workspace = \"References\"", "RF-1 RF-2 RF-3")]
        [InlineData("Location.Workspace.Key = \"RF\"", "RF-1 RF-2 RF-3")]
        [InlineData("Location.Next = \"Shelf 2\"", "RF-1 RF-3")]
        [InlineData("Location.Next.Room = \"South\"", "RF-1 RF-3")]
        [InlineData("Location.Next.Next.Room is null", "RF-1 RF-2 RF-3 RF-4 RF-T1 RF-T2")]
        [InlineData("Location.Created is not null", "RF-1 RF-2 RF-3")]
        public void Reference(string wql, string expected)
        {
            // arrange
            var connection = $"{nameof(UnitTestObjectFieldAttributes)}.{nameof(Reference)}.{wql}";
            SeedReferences(connection);
            var parser = new WqlParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(ReferenceFields()))
            {
                parser.RegisterAttribute(attribute);
            }

            var statement = parser.Parse(wql);
            using var db = CoreHubFixture.CreateDbContext(connection);
            var objects = db.Objects.ToList();

            // act
            var inMemory = statement.ToQuery().Apply(objects.AsQueryable()).Select(x => x.Key).Order().ToList();
            var stored = statement.ToQuery(WqlQueryMode.Translatable).Apply(db.Objects).Select(x => x.Key).ToList().Order().ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(expected.Split(' '), inMemory);
            Assert.Equal(expected.Split(' '), stored);
            Assert.Contains(db.Values, x => x.Data == ShelfOneId.ToString());
        }

        /// <summary>
        /// Tests that a path naming no member of the objects a reference names, or one into
        /// a field that is no reference, cannot be named in a statement.
        /// </summary>
        /// <param name="wql">The statement.</param>
        [Theory]
        [InlineData("Location.Missing = 1")]
        [InlineData("Location.Room.Summary = \"x\"")]
        [InlineData("Room.Summary = \"x\"")]
        [InlineData("Location.Next.Missing = 1")]
        public void ReferencePathRefused(string wql)
        {
            // arrange
            var parser = new WqlParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(ReferenceFields()))
            {
                parser.RegisterAttribute(attribute);
            }

            // act
            var statement = parser.Parse(wql);

            // validation
            Assert.True(statement.HasErrors);
        }

        /// <summary>
        /// Tests the names a path into a reference continues with, and the name a statement
        /// keeps for a path.
        /// </summary>
        [Fact]
        public void ReferencePathMembers()
        {
            // arrange
            var parser = new WqlParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(ReferenceFields()))
            {
                parser.RegisterAttribute(attribute);
            }

            // act
            var location = Assert.IsAssignableFrom<IWqlPathAttribute<ObjectEntity>>(parser.FindAttribute("location"));
            var next = Assert.IsAssignableFrom<IWqlPathAttribute<ObjectEntity>>(parser.FindAttribute("Location.next"));
            var room = Assert.IsAssignableFrom<IWqlPathAttribute<ObjectEntity>>(parser.FindAttribute("Location.Room"));

            // validation
            Assert.Contains("Summary", location.Members);
            Assert.Contains("Room", location.Members);
            Assert.Contains("Next", next.Members);
            Assert.Empty(room.Members);
            Assert.Equal("Location.Next.Room", parser.FindAttribute("location.NEXT.room")?.Name);
            Assert.Equal("Location.Workspace.Name", parser.FindAttribute("Location.workspace.name")?.Name);
        }

        /// <summary>
        /// Tests that an ordering by a reference reads the summaries per object.
        /// </summary>
        [Fact]
        public void ReferenceOrder()
        {
            // arrange
            var connection = $"{nameof(UnitTestObjectFieldAttributes)}.{nameof(ReferenceOrder)}";
            SeedReferences(connection);
            var parser = new WqlParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(ReferenceFields()))
            {
                parser.RegisterAttribute(attribute);
            }

            using var db = CoreHubFixture.CreateDbContext(connection);

            // act
            var keys = parser.Parse("Location is not null order by Location desc")
                .ToQuery()
                .Apply(db.Objects.ToList().AsQueryable())
                .Select(x => x.Key)
                .ToList();

            // validation
            Assert.Equal(["RF-2", "RF-3", "RF-1"], keys);
        }

        /// <summary>
        /// Tests that a reference of the object to a record compares as the text the record
        /// marks (a workspace as its name), in the store, without a path into it.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the matches, or empty.</param>
        [Theory]
        [InlineData("Workspace = \"Field attributes\"", "FA-1 FA-2 FA-3 FA-4")]
        [InlineData("Workspace ~ \"field\"", "FA-1 FA-2 FA-3 FA-4")]
        [InlineData("Workspace ~ \"inventory\"", "")]
        [InlineData("Workspace.Key = \"FA\" order by Workspace", "FA-1 FA-2 FA-3 FA-4")]
        public void ReferenceAsText(string wql, string expected)
        {
            // arrange
            var connection = $"{nameof(UnitTestObjectFieldAttributes)}.{nameof(ReferenceAsText)}";
            Seed(connection);
            var statement = new WqlParser<ObjectEntity>().Parse(wql);
            using var db = CoreHubFixture.CreateDbContext(connection);

            // act
            var keys = statement.ToQuery(WqlQueryMode.Translatable).Apply(db.Objects).Select(x => x.Key).ToList().Order();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), keys);
        }

        /// <summary>
        /// Tests that a password field cannot be named in a statement.
        /// </summary>
        [Fact]
        public void PasswordRefused()
        {
            // arrange
            var parser = new WqlParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(Fields()))
            {
                parser.RegisterAttribute(attribute);
            }

            // act
            var statement = parser.Parse("Secret = \"hash\"");

            // validation
            Assert.True(statement.HasErrors);
        }

        /// <summary>
        /// Returns the test fields.
        /// </summary>
        /// <returns>The fields.</returns>
        private static List<Field> Fields()
        {
            return [.. FieldRows.Select(x => new Field { Id = x.Id, ClassId = x.ClassId, Name = x.Name, FieldType = x.Type })];
        }

        private static readonly Guid ReferenceWorkspaceId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E21");
        private static readonly Guid ReferenceClassId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E22");
        private static readonly Guid ReferenceFieldId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E23");
        private static readonly Guid ShelfOneId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E24");
        private static readonly Guid ShelfTwoId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E25");

        private static readonly Guid RoomFieldId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E26");
        private static readonly Guid NextFieldId = Guid.Parse("5A0C1E2F-0B6D-4E21-9C41-7D2B8F3A1E27");

        /// <summary>
        /// Returns the fields of the reference tests: the reference <c>Location</c>, the text
        /// <c>Room</c> and the reference <c>Next</c>.
        /// </summary>
        /// <returns>The fields.</returns>
        private static List<Field> ReferenceFields()
        {
            return
            [
                new Field { Id = ReferenceFieldId, ClassId = ReferenceClassId, Name = "Location", FieldType = FieldType.Reference },
                new Field { Id = RoomFieldId, ClassId = ReferenceClassId, Name = "Room", FieldType = FieldType.Text },
                new Field { Id = NextFieldId, ClassId = ReferenceClassId, Name = "Next", FieldType = FieldType.Reference }
            ];
        }

        /// <summary>
        /// Seeds two target objects and objects referencing one, both, none or an object that
        /// does not exist. The first target is in the room North, has a description and names
        /// the second as its next; the second is in the room South.
        /// </summary>
        /// <param name="connection">The in-memory database name.</param>
        private static void SeedReferences(string connection)
        {
            CoreHubFixture.Initialize(connection);

            using var db = CoreHubFixture.CreateDbContext(connection);

            if (db.Workspaces.Any(x => x.Id == ReferenceWorkspaceId))
            {
                return;
            }

            db.Workspaces.Add(new Workspace { Id = ReferenceWorkspaceId, Key = "RF", Name = "References" });
            db.Classes.Add(new Class { Id = ReferenceClassId, Name = "Item", WorkspaceId = ReferenceWorkspaceId });
            db.Fields.AddRange(ReferenceFields());

            var rows = new (Guid Id, string Key, string Summary, string Reference)[]
            {
                (ShelfOneId, "RF-T1", "Shelf 1", null),
                (ShelfTwoId, "RF-T2", "Shelf 2", null),
                (Guid.NewGuid(), "RF-1", "first", ShelfOneId.ToString()),
                (Guid.NewGuid(), "RF-2", "second", ShelfTwoId.ToString()),
                (Guid.NewGuid(), "RF-3", "third", $"{ShelfOneId};{ShelfTwoId}"),
                (Guid.NewGuid(), "RF-4", "fourth", Guid.NewGuid().ToString())
            };

            foreach (var (id, key, summary, reference) in rows)
            {
                db.Objects.Add(new ObjectEntity
                {
                    Id = id,
                    Key = key,
                    Summary = summary,
                    Description = id == ShelfOneId ? Prose("Metal shelf") : null,
                    WorkspaceId = ReferenceWorkspaceId,
                    ClassId = ReferenceClassId,
                    Created = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                });

                if (reference is not null)
                {
                    db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = id, FieldId = ReferenceFieldId, Data = reference });
                }
            }

            db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = ShelfOneId, FieldId = RoomFieldId, Data = "North" });
            db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = ShelfTwoId, FieldId = RoomFieldId, Data = "South" });
            db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = ShelfOneId, FieldId = NextFieldId, Data = ShelfTwoId.ToString() });

            db.SaveChanges();
        }

        /// <summary>
        /// Writes an editor document of one paragraph.
        /// </summary>
        /// <param name="text">The text of the paragraph.</param>
        /// <returns>The stored document.</returns>
        private static string Prose(string text)
        {
            return "{\"version\":1,\"doc\":{\"type\":\"doc\",\"children\":[{\"type\":\"p\",\"children\":[{\"type\":\"text\",\"text\":\"" + text + "\"}]}]}}";
        }

        /// <summary>
        /// Seeds the workspace, the classes, their fields, the objects and their values.
        /// </summary>
        /// <param name="connection">The in-memory database name.</param>
        private static void Seed(string connection)
        {
            CoreHubFixture.Initialize(connection);

            using var db = CoreHubFixture.CreateDbContext(connection);

            if (db.Workspaces.Any(x => x.Id == WorkspaceId))
            {
                return;
            }

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "FA", Name = "Field attributes" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Story", WorkspaceId = WorkspaceId });
            db.Classes.Add(new Class { Id = OtherClassId, Name = "Bug", WorkspaceId = WorkspaceId });
            db.Fields.AddRange(Fields());

            foreach (var (key, classId, values) in ObjectRows)
            {
                var item = new ObjectEntity
                {
                    Id = Guid.NewGuid(),
                    Key = key,
                    Summary = key == "FA-1" ? "one" : "other",
                    WorkspaceId = WorkspaceId,
                    ClassId = classId
                };

                db.Objects.Add(item);

                foreach (var (name, data) in values)
                {
                    var field = FieldRows.First(x => x.ClassId == classId && x.Name == name);
                    db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = item.Id, FieldId = field.Id, Data = data });
                }
            }

            db.SaveChanges();
        }
    }
}
