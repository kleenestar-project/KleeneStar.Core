using KleeneStar.Core.WebIdentity;
using KleeneStar.Model.Entities;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.Test.WebIdentity
{
    /// <summary>
    /// Tests who is responsible for somebody: the lowest unit answers, one that names nobody who
    /// could decide passes the question on to the one above it, units that disagree answer
    /// nothing, and a field of an object can name the unit instead of a person.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestResponsibility
    {
        private const string Head = OrganizationResponsibility.Head;
        private const string Problem = "kleenestar.core:responsibility.problem.";

        private static readonly Guid WorkspaceId = Guid.Parse("4E570000-0000-4000-8000-000000000001");
        private static readonly Guid ClassId = Guid.Parse("4E570000-0000-4000-8000-000000000002");
        private static readonly Guid TenantId = Guid.Parse("4E570000-0000-4000-8000-000000000003");
        private static readonly Guid Ada = Guid.Parse("4E570000-0000-4000-8000-000000000011");
        private static readonly Guid Ben = Guid.Parse("4E570000-0000-4000-8000-000000000012");
        private static readonly Guid Cleo = Guid.Parse("4E570000-0000-4000-8000-000000000013");
        private static readonly Guid Gone = Guid.Parse("4E570000-0000-4000-8000-000000000014");

        /// <summary>
        /// Seeds four accounts, of which the last is disabled.
        /// </summary>
        /// <param name="database">The database.</param>
        private static void Seed(string database)
        {
            CoreHubFixture.Initialize("responsibility-" + database);

            using var db = CoreHubFixture.CreateDbContext("responsibility-" + database);

            db.Workspaces.Add(new Workspace { Id = WorkspaceId, Key = "UNI", Name = "Units" });
            db.Classes.Add(new Class { Id = ClassId, Name = "Order", WorkspaceId = WorkspaceId });

            foreach (var (id, name) in new[] { (Ada, "Ada"), (Ben, "Ben"), (Cleo, "Cleo"), (Gone, "Gone") })
            {
                db.Identities.Add(new Identity { Id = id, Name = name, UserName = name.ToLowerInvariant(), Email = $"{name}@example.com", PasswordHash = "x", State = id == Gone ? IdentityState.Disabled : IdentityState.Active });
            }

            db.SaveChanges();
        }

        /// <summary>
        /// Adds an organization.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="parentId">The organization above, or <see langword="null"/>.</param>
        /// <param name="members">The accounts that belong to it.</param>
        /// <param name="heads">Its heads.</param>
        /// <param name="configure">Changes it before it is added.</param>
        /// <returns>The id.</returns>
        private static Guid Unit(string name, Guid? parentId, Guid[] members, Guid[] heads, Action<Organization> configure = null)
        {
            var organization = new Organization { Id = Guid.NewGuid(), Name = name, ParentId = parentId, IdentityIds = [.. members] };

            if (heads.Length > 0)
            {
                organization.Responsibilities.Add(new OrganizationResponsibility { Function = Head, IdentityIds = [.. heads] });
            }

            configure?.Invoke(organization);
            CoreHub.OrganizationManager.Add(organization);

            return organization.Id;
        }

        /// <summary>
        /// Adds a group with members.
        /// </summary>
        /// <param name="state">The state.</param>
        /// <param name="members">The accounts.</param>
        /// <returns>The id.</returns>
        private static Guid Team(GroupState state, params Guid[] members)
        {
            var id = Guid.NewGuid();

            CoreHub.GroupManager.Add(new Group { Id = id, Name = id.ToString(), State = state });
            CoreHub.GroupManager.ChangeMembers(id, members, []);

            return id;
        }

        /// <summary>
        /// Asks for the head of an account's unit.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="excluded">Who may not decide.</param>
        /// <returns>The answer.</returns>
        private static ResponsibilityLookup HeadOf(Guid identityId, params Guid[] excluded)
        {
            return Responsibility.Load().Of(identityId, Head, excluded);
        }

        /// <summary>
        /// The lowest unit that names somebody answers; the request of a head climbs on, and at
        /// the top nobody is left.
        /// </summary>
        [Fact]
        public void Head_IsSearchedUpwards()
        {
            Seed(nameof(Head_IsSearchedUpwards));

            var company = Unit("Company", null, [Cleo], [Cleo]);
            var sales = Unit("Sales", company, [Ben], [Ben]);

            Unit("Field staff", sales, [Ada], []);

            Assert.Equal([Ben], HeadOf(Ada).Identities);
            Assert.Equal([Cleo], HeadOf(Ben).Identities);
            Assert.Equal([Cleo], HeadOf(Ada, Ben).Identities);
            Assert.Equal(Problem + "vacant", HeadOf(Cleo).Problem);
            Assert.Equal(Problem + "applicant", HeadOf(Guid.NewGuid()).Problem);
            Assert.Equal((1, 3), Responsibility.Load().Count(Head));
        }

        /// <summary>
        /// A head whose account is not active does not decide; the next higher one does. One of
        /// two heads that left is simply missing.
        /// </summary>
        [Fact]
        public void Head_WhoLeftIsPassedOver()
        {
            Seed(nameof(Head_WhoLeftIsPassedOver));

            var company = Unit("Company", null, [], [Gone, Cleo]);

            Unit("Sales", company, [Ada], [Gone]);

            Assert.Equal([Cleo], HeadOf(Ada).Identities);
            Assert.Equal(Problem + "unit", HeadOf(Gone).Problem);
        }

        /// <summary>
        /// A group leads as long as somebody in it can decide.
        /// </summary>
        [Fact]
        public void Head_MayBeAGroup()
        {
            Seed(nameof(Head_MayBeAGroup));

            var board = Team(GroupState.Active, Ada, Ben);
            var lonely = Team(GroupState.Active, Ada, Gone);
            var disabled = Team(GroupState.Disabled, Ben);
            var company = Unit("Company", null, [], [], x => x.Responsibilities = [new() { Function = "HEAD", GroupIds = [board] }]);

            Unit("Sales", company, [Ada], [], x => x.Responsibilities = [new() { Function = Head, GroupIds = [lonely, disabled] }]);

            Assert.Equal([board], HeadOf(Ada).Groups);
            Assert.Equal(Problem + "vacant", HeadOf(Ada, Ben).Problem);
        }

        /// <summary>
        /// Somebody in several units has one head when these agree. A unit without an answer has
        /// no say, since organizations also serve as circles things are shared with.
        /// </summary>
        [Fact]
        public void Head_OfSeveralUnits()
        {
            Seed(nameof(Head_OfSeveralUnits));
            Unit("Sales", null, [Ada], [Ben]);
            Unit("Choir", null, [Ada], []);

            Assert.Equal([Ben], HeadOf(Ada).Identities);

            Unit("Project", null, [Ada], [Ben]);
            Assert.Equal([Ben], HeadOf(Ada).Identities);

            Unit("Works council", null, [Ada], [Cleo]);
            Assert.Equal(Problem + "ambiguous", HeadOf(Ada).Problem);
        }

        /// <summary>
        /// Who belongs to a unit through a tenant or a group has its head as well.
        /// </summary>
        [Fact]
        public void Head_ReachesMembersOfTenantsAndGroups()
        {
            Seed(nameof(Head_ReachesMembersOfTenantsAndGroups));

            using (var db = CoreHubFixture.CreateDbContext("responsibility-" + nameof(Head_ReachesMembersOfTenantsAndGroups)))
            {
                db.Identities.Single(x => x.Id == Ben).TenantId = TenantId;
                db.SaveChanges();
            }

            var team = Team(GroupState.Active, Ada);

            Unit("Sales", null, [], [Cleo], x => { x.GroupIds = [team]; x.TenantIds = [TenantId]; });

            Assert.Equal([Cleo], HeadOf(Ada).Identities);
            Assert.Equal([Cleo], HeadOf(Ben).Identities);
        }

        /// <summary>
        /// A named function is looked up like the head, ignoring case, and the head itself is not
        /// among the functions offered.
        /// </summary>
        [Fact]
        public void Function_IsSearchedUpwards()
        {
            Seed(nameof(Function_IsSearchedUpwards));

            var company = Unit("Company", null, [], [Cleo], x => x.Responsibilities.Add(new() { Function = "Budget", IdentityIds = [Ben] }));

            Unit("Sales", company, [Ada], [Cleo], x => x.Responsibilities.Add(new() { Function = "travel", IdentityIds = [Ada] }));

            var responsibility = Responsibility.Load();

            Assert.Equal(["Budget", "travel"], Responsibility.Functions());
            Assert.Equal([Ben], responsibility.Of(Ada, "budget", []).Identities);

            // only the head never answers for themselves; who may not decide is for the caller to say
            Assert.Equal([Ada], responsibility.Of(Ada, "Travel", []).Identities);
            Assert.Equal(Problem + "vacant", responsibility.Of(Ada, "Travel", [Ada]).Problem);
            Assert.Equal(Problem + "vacant", responsibility.Of(Ada, "Parking", []).Problem);
        }

        /// <summary>
        /// Organizations that stand above each other in a circle end the search.
        /// </summary>
        [Fact]
        public void Circle_EndsTheSearch()
        {
            Seed(nameof(Circle_EndsTheSearch));

            var (first, second) = (Guid.NewGuid(), Guid.NewGuid());

            // the manager refuses a circle; two administrators at once may still leave one
            using (var db = CoreHubFixture.CreateDbContext("responsibility-" + nameof(Circle_EndsTheSearch)))
            {
                db.Organizations.AddRange(new Organization { Id = first, Name = "First", ParentId = second, IdentityIds = [Ada] }, new Organization { Id = second, Name = "Second", ParentId = first });
                db.SaveChanges();
            }

            Assert.NotNull(HeadOf(Ada).Problem);
        }

        /// <summary>
        /// A field names the unit by its name or a code, a reference by the key or the summary of
        /// its target, a user field by the unit of the account. Nothing else is guessed.
        /// </summary>
        /// <param name="type">The type of the field.</param>
        /// <param name="data">The value.</param>
        /// <param name="expected">The user name of the head, or the end of the key of the reason.</param>
        [Theory]
        [InlineData(FieldType.Text, "sales", "ben")]
        [InlineData(FieldType.Text, " ab-1 ", "ben")]
        [InlineData(FieldType.Text, "R&D; Labs", "cleo")]
        [InlineData(FieldType.Number, "4711", "ben")]
        [InlineData(FieldType.Choice, "Sales;4711", "ben")]
        [InlineData(FieldType.Choice, "Sales;R&D; Labs", "field.unknown")]
        [InlineData(FieldType.Tag, "4711,0815", "ambiguous")]
        [InlineData(FieldType.Text, "4712", "field.unknown")]
        [InlineData(FieldType.Text, "", "field.empty")]
        [InlineData(FieldType.User, "ada", "ben")]
        [InlineData(FieldType.User, "Ben", "vacant")]
        [InlineData(FieldType.User, "Cleo", "unit")]
        [InlineData(FieldType.User, "nobody", "field.unknown")]
        [InlineData(FieldType.Reference, "summary", "ben")]
        [InlineData(FieldType.Reference, "key", "cleo")]
        [InlineData(FieldType.Reference, "other", "field.unknown")]
        public void Field_NamesTheUnit(FieldType type, string data, string expected)
        {
            var database = $"{nameof(Field_NamesTheUnit)}{type}{data}";
            Seed(database);
            Unit("Sales", null, [Ada, Ben], [Ben], x => x.Codes = ["4711", "AB-1"]);
            Unit("R&D; Labs", null, [], [Cleo], x => x.Codes = ["0815", "ITEM-2"]);

            var field = new Field { Id = Guid.NewGuid(), Name = "Unit", ClassId = ClassId, FieldType = type, State = FieldState.Active };
            var order = new ObjectEntity(Guid.NewGuid()) { Key = "ORD-1", Summary = "Order", WorkspaceId = WorkspaceId, ClassId = ClassId };
            var targets = new Dictionary<string, ObjectEntity>
            {
                ["summary"] = new(Guid.NewGuid()) { Key = "ITEM-1", Summary = "4711", WorkspaceId = WorkspaceId, ClassId = ClassId },
                ["key"] = new(Guid.NewGuid()) { Key = "ITEM-2", Summary = "Laboratory", WorkspaceId = WorkspaceId, ClassId = ClassId },
                ["other"] = new(Guid.NewGuid()) { Key = "ITEM-3", Summary = "Canteen", WorkspaceId = WorkspaceId, ClassId = ClassId }
            };

            using (var db = CoreHubFixture.CreateDbContext("responsibility-" + database))
            {
                db.Fields.Add(field);
                db.Objects.Add(order);
                db.Objects.AddRange(targets.Values);
                db.SaveChanges();
            }

            CoreHub.ValueManager.Add(new Value { ObjectId = order.Id, FieldId = field.Id, Data = type == FieldType.Reference ? targets[data].Id.ToString() : data });
            Assert.True(Responsibility.NamesUnit(field));

            var found = Responsibility.Load().Of(order, field, Head, []);

            if (found.Problem is null)
            {
                Assert.Equal(expected, CoreHub.IdentityManager.GetIdentity(Assert.Single(found.Identities)).UserName);
            }
            else
            {
                Assert.Equal(Problem + expected, found.Problem);
            }
        }
    }
}
