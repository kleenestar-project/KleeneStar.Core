using KleeneStar.Model.Entities;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebParameter;
using OrganizationsApi = global::KleeneStar.Core.WWW.Api._1_.Organizations.Index;

namespace KleeneStar.Core.Test.WWW.Api
{
    /// <summary>
    /// Tests how the responsibilities of an organization are saved: they decide who approves for
    /// others, so what cannot be read or is not unique is refused, and a body that does not speak
    /// of them changes nothing.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestOrganizationsEndpoint
    {
        private static readonly Guid OrganizationId = Guid.Parse("06A00000-0000-4000-8000-000000000001");
        private static readonly Guid GroupId = Guid.Parse("06A00000-0000-4000-8000-000000000002");

        /// <summary>
        /// Signs an administrator in and adds a group and an organization.
        /// </summary>
        /// <param name="name">The name of the test.</param>
        /// <param name="headId">The account that leads the organization.</param>
        /// <returns>The fixture.</returns>
        private static SecondFactorFixture Seed(string name, out Guid headId)
        {
            var fixture = new SecondFactorFixture(name) { Confirmed = true };
            var administrator = SecondFactorFixture.Add("administrator");

            if (CoreHub.GroupManager.GetGroup(Group.AdministratorsId) is null)
            {
                CoreHub.GroupManager.Add(new Group { Id = Group.AdministratorsId, Name = "Administrators", State = GroupState.Active });
            }

            CoreHub.GroupManager.ChangeMembers(Group.AdministratorsId, [administrator.Id], []);
            CoreHub.GroupManager.Add(new Group { Id = GroupId, Name = "Controlling", State = GroupState.Active });
            headId = SecondFactorFixture.Add("head").Id;
            CoreHub.OrganizationManager.Add(new Organization
            {
                Id = OrganizationId,
                Name = "Sales",
                Codes = ["4711"],
                Responsibilities = [new() { Function = OrganizationResponsibility.Head, IdentityIds = [headId] }, new() { Function = "Budget", GroupIds = [GroupId] }]
            });
            fixture.Caller = administrator;

            return fixture;
        }

        /// <summary>
        /// Saves a body.
        /// </summary>
        /// <param name="body">The values as the form posts them.</param>
        /// <returns>The status.</returns>
        private static int Save(object body)
        {
            var request = SecondFactorFixture.Post(new { });

            typeof(Request).GetProperty(nameof(Request.Content)).SetValue(request, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(body)));

            return new OrganizationsApi().Save(request).Status;
        }

        /// <summary>
        /// Returns an organization as it is stored.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <returns>The organization, or <see langword="null"/>.</returns>
        private static Organization Stored(string name)
        {
            return CoreHub.OrganizationManager.GetOrganizations().SingleOrDefault(x => x.Name == name);
        }

        /// <summary>
        /// Writes the tree of the editor.
        /// </summary>
        /// <param name="functions">The functions with the ids of who carries them.</param>
        /// <returns>The tree.</returns>
        private static string Tree(params (string Name, Guid[] Holders)[] functions)
        {
            return JsonSerializer.Serialize(functions.Select(x => new
            {
                type = "function",
                fields = new { name = x.Name },
                branches = new[] { new { key = "holders", blocks = x.Holders.Select(id => new { type = id == GroupId ? "group" : "account", fields = new { name = id } }) } }
            }));
        }

        /// <summary>
        /// What the form shows is what it saves: head, functions and codes come back unchanged.
        /// </summary>
        [Fact]
        public void Save_KeepsWhatTheFormLoaded()
        {
            using var fixture = Seed(nameof(Save_KeepsWhatTheFormLoaded), out var headId);
            var request = (Request)SecondFactorFixture.Post(new { }, "GET");

            request.AddParameter(new Parameter("id", OrganizationId.ToString(), ParameterScope.Parameter));

            var loaded = JsonNode.Parse((byte[])new OrganizationsApi().Retrieve(request).Content)["data"];

            Assert.Equal(headId.ToString(), (string)loaded["headIds"]);
            Assert.Equal("4711", (string)loaded["codes"]);
            Assert.Equal(200, Save(loaded));

            var stored = Stored("Sales");

            Assert.Equal([(OrganizationResponsibility.Head, 1, 0), ("Budget", 0, 1)], stored.Responsibilities.Select(x => (x.Function, x.IdentityIds.Count, x.GroupIds.Count)));
            Assert.Equal(["4711"], stored.Codes);
        }

        /// <summary>
        /// Accounts and groups lead and carry functions; the built-in group of everybody and ids
        /// of nobody do not.
        /// </summary>
        [Fact]
        public void Save_ReadsAccountsAndGroups()
        {
            using var fixture = Seed(nameof(Save_ReadsAccountsAndGroups), out var headId);

            Assert.Equal(200, Save(new
            {
                name = "Purchasing",
                headIds = $"{GroupId};{headId};{Group.AuthenticatedId};{Guid.NewGuid()}",
                responsibilities = Tree((" Travel  costs ", [headId, GroupId])),
                codes = "K 1\r\nK 2\nk 1\n"
            }));

            var stored = Stored("Purchasing");

            Assert.Equal([OrganizationResponsibility.Head, "Travel costs"], stored.Responsibilities.Select(x => x.Function));
            Assert.All(stored.Responsibilities, x => Assert.Equal((headId, GroupId), (Assert.Single(x.IdentityIds), Assert.Single(x.GroupIds))));
            Assert.Equal(["K 1", "K 2"], stored.Codes);
        }

        /// <summary>
        /// A body that does not speak of responsibilities and codes leaves them; an emptied form
        /// removes them.
        /// </summary>
        [Fact]
        public void Save_ChangesOnlyWhatIsNamed()
        {
            using var fixture = Seed(nameof(Save_ChangesOnlyWhatIsNamed), out _);

            Assert.Equal(200, Save(new { id = OrganizationId, name = "Sales" }));
            Assert.Equal(2, Stored("Sales").Responsibilities.Count);
            Assert.Equal(["4711"], Stored("Sales").Codes);

            Assert.Equal(200, Save(new { id = OrganizationId, name = "Sales", headIds = "", responsibilities = "", codes = "" }));
            Assert.Empty(Stored("Sales").Responsibilities);
            Assert.Empty(Stored("Sales").Codes);
        }

        /// <summary>
        /// A function a step could not name, one listed twice or carried by nobody, and a tree
        /// that does not read are refused.
        /// </summary>
        /// <param name="name">The function.</param>
        [Theory]
        [InlineData("")]
        [InlineData("head")]
        [InlineData("Budget, Travel")]
        [InlineData("Budget: Travel")]
        [InlineData("Budget@Sales")]
        [InlineData("what if")]
        [InlineData("what if nothing")]
        [InlineData("everything else here")]
        public void Save_RefusesWhatAStepCannotName(string name)
        {
            using var fixture = Seed(nameof(Save_RefusesWhatAStepCannotName) + name, out var headId);

            Assert.Equal(400, Save(new { name = "Logistics", responsibilities = Tree((name, [headId])) }));
            Assert.Equal(400, Save(new { name = "Logistics", responsibilities = Tree(("Budget", [headId]), ("budget", [headId])) }));
            Assert.Equal(400, Save(new { name = "Logistics", responsibilities = Tree(("Budget", [Guid.NewGuid()])) }));
            Assert.Equal(400, Save(new { name = "Logistics", responsibilities = "{" }));
            Assert.Null(Stored("Logistics"));
        }

        /// <summary>
        /// A code or name that already stands for another organization is refused: an object
        /// naming it would mean two.
        /// </summary>
        [Fact]
        public void Save_RefusesATakenCode()
        {
            using var fixture = Seed(nameof(Save_RefusesATakenCode), out _);

            Assert.Equal(400, Save(new { name = "Purchasing", codes = "4711" }));
            Assert.Equal(400, Save(new { name = "Purchasing", codes = "sales" }));
            Assert.Equal(400, Save(new { name = "4711" }));
            Assert.Equal(200, Save(new { name = "Purchasing", codes = "4712\nPurchasing" }));
        }

        /// <summary>
        /// Only administrators say who approves for others.
        /// </summary>
        [Fact]
        public void Save_IsForAdministrators()
        {
            using var fixture = Seed(nameof(Save_IsForAdministrators), out var headId);

            fixture.Caller = CoreHub.IdentityManager.GetIdentity(headId);

            Assert.Equal(403, Save(new { id = OrganizationId, name = "Sales", headIds = "" }));
            Assert.Equal(2, Stored("Sales").Responsibilities.Count);
        }
    }
}
