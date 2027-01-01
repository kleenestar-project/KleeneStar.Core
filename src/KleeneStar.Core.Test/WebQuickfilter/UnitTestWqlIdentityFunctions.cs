using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using WebExpress.WebIndex.Wql;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebQuickfilter
{
    /// <summary>
    /// Tests the WQL functions of the acting account, <c>currentUser()</c> and
    /// <c>currentGroups()</c> (<see cref="WqlIdentityFunctions"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestWqlIdentityFunctions
    {
        private static readonly Guid WorkspaceId = Guid.Parse("6B1D2F30-1C7E-4F32-8D52-8E3C9A4B2F01");
        private static readonly Guid ClassId = Guid.Parse("6B1D2F30-1C7E-4F32-8D52-8E3C9A4B2F02");
        private static readonly Guid OwnerFieldId = Guid.Parse("6B1D2F30-1C7E-4F32-8D52-8E3C9A4B2F03");
        private static readonly Guid TeamFieldId = Guid.Parse("6B1D2F30-1C7E-4F32-8D52-8E3C9A4B2F04");
        private static readonly Guid AnikaId = Guid.Parse("6B1D2F30-1C7E-4F32-8D52-8E3C9A4B2F11");
        private static readonly Guid BobId = Guid.Parse("6B1D2F30-1C7E-4F32-8D52-8E3C9A4B2F12");
        private static readonly Guid CabId = Guid.Parse("6B1D2F30-1C7E-4F32-8D52-8E3C9A4B2F21");
        private static readonly Guid RetiredId = Guid.Parse("6B1D2F30-1C7E-4F32-8D52-8E3C9A4B2F22");

        /// <summary>
        /// Tests that the functions select by the acting account, in memory and in the store
        /// alike: <c>currentUser()</c> against the assignee and a user field,
        /// <c>currentGroups()</c> after in and not in against a text field.
        /// </summary>
        /// <param name="actor">The acting account: anika, bob or nobody.</param>
        /// <param name="wql">The statement.</param>
        /// <param name="expected">The keys of the matches, blank for none.</param>
        [Theory]
        [InlineData("anika", "Assignee = currentUser()", "IF-1")]
        [InlineData("anika", "assignee = CURRENTUSER()", "IF-1")]
        [InlineData("bob", "Assignee = currentUser()", "IF-2")]
        [InlineData("nobody", "Assignee = currentUser()", "")]
        [InlineData("anika", "Owner = currentUser()", "IF-1")]
        [InlineData("anika", "Assignee = currentUser() or Owner = currentUser()", "IF-1")]
        [InlineData("anika", "Team in currentGroups()", "IF-1")]
        [InlineData("anika", "Team in (\"Ops\", currentGroups())", "IF-1 IF-2")]
        [InlineData("anika", "Team not in currentGroups()", "IF-2 IF-3")]
        [InlineData("bob", "Team in currentGroups()", "")]
        [InlineData("nobody", "Team in currentGroups()", "")]
        public void Filter(string actor, string wql, string expected)
        {
            // arrange
            var connection = $"{nameof(UnitTestWqlIdentityFunctions)}.{nameof(Filter)}.{actor}.{wql}";
            Seed(connection);
            var parser = Parser();
            using var db = CoreHubFixture.CreateDbContext(connection);
            var objects = db.Objects.Include(x => x.Assignee).ToList();
            using var identity = actor switch
            {
                "anika" => CoreHub.SessionManager.BeginIdentity(AnikaId),
                "bob" => CoreHub.SessionManager.BeginIdentity(BobId),
                _ => null
            };

            // act
            var statement = parser.Parse(wql);
            var inMemory = statement.ToQuery().Apply(objects.AsQueryable()).Select(x => x.Key).Order().ToList();
            var stored = statement.ToQuery(WqlQueryMode.Translatable).Apply(db.Objects).Select(x => x.Key).ToList().Order().ToList();

            // validation
            Assert.False(statement.HasErrors, statement.Error?.Message);
            Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), inMemory);
            Assert.Equal(expected.Split(' ', StringSplitOptions.RemoveEmptyEntries), stored);
        }

        /// <summary>
        /// Tests the values of the functions: the display name of the account and the names
        /// of its active groups with the built-in ones, for nobody none and the anonymous group.
        /// </summary>
        [Fact]
        public void Values()
        {
            // arrange
            Seed(nameof(Values));

            // act
            string anika;
            IReadOnlyList<string> anikaGroups;

            using (CoreHub.SessionManager.BeginIdentity(AnikaId))
            {
                anika = WqlIdentityFunctions.CurrentUserName();
                anikaGroups = WqlIdentityFunctions.CurrentGroupNames();
            }

            var nobody = WqlIdentityFunctions.CurrentUserName();
            var nobodyGroups = WqlIdentityFunctions.CurrentGroupNames();

            // validation
            Assert.Equal("Anika Singh", anika);
            Assert.Contains("CAB", anikaGroups);
            Assert.DoesNotContain("Retired", anikaGroups);
            Assert.Contains("Signed-in users", anikaGroups);
            Assert.Contains("Anonymous", anikaGroups);
            Assert.Null(nobody);
            Assert.Equal(["Anonymous"], nobodyGroups);
        }

        /// <summary>
        /// Tests that the parser of KleeneStar knows both functions without a host, and that
        /// <c>currentGroups()</c> is refused where no list stands.
        /// </summary>
        /// <param name="wql">The statement.</param>
        /// <param name="valid">Whether the statement is valid.</param>
        [Theory]
        [InlineData("Assignee = currentUser()", true)]
        [InlineData("Assignee in (currentUser(), \"Bob Brown\")", true)]
        [InlineData("Assignee.Name in currentGroups()", true)]
        [InlineData("Assignee = currentGroups()", false)]
        [InlineData("currentGroups() = \"CAB\"", false)]
        [InlineData("Assignee = currentUser(1)", false)]
        public void Parse(string wql, bool valid)
        {
            // act
            var parser = WqlWithin.CreateParser<ObjectEntity>();
            var statement = parser.Parse(wql);

            // validation
            Assert.Contains(WqlIdentityFunctions.CurrentUser.ToLowerInvariant(), parser.FunctionNames);
            Assert.Contains(WqlIdentityFunctions.CurrentGroups.ToLowerInvariant(), parser.SetFunctionNames);
            Assert.Equal(valid, !statement.HasErrors);
        }

        /// <summary>
        /// Builds the parser of KleeneStar with the fields of the test class.
        /// </summary>
        /// <returns>The parser.</returns>
        private static WqlParser<ObjectEntity> Parser()
        {
            var parser = WqlWithin.CreateParser<ObjectEntity>();

            foreach (var attribute in ObjectFieldAttributes.Of(Fields()))
            {
                parser.RegisterAttribute(attribute);
            }

            return parser;
        }

        /// <summary>
        /// Returns the fields of the test class: the user field <c>Owner</c> and the text
        /// field <c>Team</c>.
        /// </summary>
        /// <returns>The fields.</returns>
        private static List<Field> Fields()
        {
            return
            [
                new Field { Id = OwnerFieldId, ClassId = ClassId, Name = "Owner", FieldType = FieldType.User },
                new Field { Id = TeamFieldId, ClassId = ClassId, Name = "Team", FieldType = FieldType.Text }
            ];
        }

        /// <summary>
        /// Seeds two accounts, Anika a member of the group CAB and of the retired group, Bob of
        /// none, and three objects: IF-1 of Anika and CAB, IF-2 of Bob and Ops, IF-3 of nobody.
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

            var anika = new Identity { Id = AnikaId, Name = "Anika Singh", UserName = "anika", Email = "anika@example.com", PasswordHash = "x" };
            var bob = new Identity { Id = BobId, Name = "Bob Brown", UserName = "bob", Email = "bob@example.com", PasswordHash = "x" };
            var cab = new Group { Id = CabId, Name = "CAB" };
            var retired = new Group { Id = RetiredId, Name = "Retired", State = GroupState.Disabled };

            db.Identities.AddRange(anika, bob);
            db.Groups.AddRange(cab, retired);

            // the built-in groups of implicit membership, as the base seeder writes them
            db.Groups.AddRange
            (
                new Group { Id = Group.AuthenticatedId, Name = "Signed-in users" },
                new Group { Id = Group.AnonymousId, Name = "Anonymous" }
            );
            db.Set<IdentityGroupMembership>().AddRange
            (
                new IdentityGroupMembership { Identity = anika, Group = cab },
                new IdentityGroupMembership { Identity = anika, Group = retired }
            );
            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "IF", Name = "Identity functions" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Task", WorkspaceId = WorkspaceId });
            db.Fields.AddRange(Fields());

            void Add(string key, Guid? assigneeId, string owner, string team)
            {
                var item = new ObjectEntity
                {
                    Id = Guid.NewGuid(),
                    Key = key,
                    Summary = key,
                    WorkspaceId = WorkspaceId,
                    ClassId = ClassId,
                    AssigneeId = assigneeId
                };

                db.Objects.Add(item);
                db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = item.Id, FieldId = OwnerFieldId, Data = owner });
                db.Values.Add(new Value { Id = Guid.NewGuid(), ObjectId = item.Id, FieldId = TeamFieldId, Data = team });
            }

            Add("IF-1", AnikaId, "Anika Singh", "CAB");
            Add("IF-2", BobId, "Bob Brown", "Ops");
            Add("IF-3", null, "", "");

            db.SaveChanges();
        }
    }
}
