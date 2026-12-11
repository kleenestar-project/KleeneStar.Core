using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System.Text.Json;
using AssigneeUsersApi = global::KleeneStar.Core.WWW.Api._1_.AssigneeUsers.Index;

namespace KleeneStar.Core.Test.WebRestApi
{
    /// <summary>
    /// Provides unit tests for the assignment of the scrum backlog: the candidates its assign
    /// dialog offers (<c>/api/1/assigneeusers</c>) and the assignee the dialog's answer is
    /// resolved into (<see cref="ScrumAssignee"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestScrumAssignee
    {
        /// <summary>
        /// Adds an account.
        /// </summary>
        /// <param name="name">The display name.</param>
        /// <param name="state">The state of the account.</param>
        /// <returns>The account.</returns>
        private static Identity AddAccount(string name, IdentityState state = IdentityState.Active)
        {
            var identity = new Identity
            {
                Id = Guid.NewGuid(),
                Name = name,
                Email = $"{name.Replace(" ", ".").ToLowerInvariant()}@kleenestar.test",
                PasswordHash = "$seed$v1$test",
                State = state
            };

            CoreHub.IdentityManager.Add(identity);

            return identity;
        }

        /// <summary>
        /// Reads the names of the candidates answered for a search term.
        /// </summary>
        /// <param name="search">The search term.</param>
        /// <returns>The names in the order answered.</returns>
        private static List<string> Names(string search)
        {
            var json = JsonSerializer.Serialize(AssigneeUsersApi.Candidates(search, Guid.Empty), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

            return [.. JsonDocument.Parse(json).RootElement.EnumerateArray().Select(x => x.GetProperty("name").GetString())];
        }

        /// <summary>
        /// Verifies that the candidates are the active accounts, ordered by name, each with its
        /// account id and initials.
        /// </summary>
        [Fact]
        public void Candidates_ListActiveAccountsByName()
        {
            CoreHubFixture.Initialize(nameof(Candidates_ListActiveAccountsByName));
            var zoe = AddAccount("Zoe Brandt");
            AddAccount("Anna Keller");
            AddAccount("Locked Person", IdentityState.Locked);

            var names = Names(null);

            Assert.Contains("Anna Keller", names);
            Assert.Contains("Zoe Brandt", names);
            Assert.DoesNotContain("Locked Person", names);
            Assert.True(names.IndexOf("Anna Keller") < names.IndexOf("Zoe Brandt"));

            var json = JsonSerializer.Serialize(AssigneeUsersApi.Candidates("zoe", Guid.Empty), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var record = JsonDocument.Parse(json).RootElement[0];
            Assert.Equal(zoe.Id.ToString(), record.GetProperty("id").GetString());
            Assert.Equal("ZB", record.GetProperty("initials").GetString());
        }

        /// <summary>
        /// Verifies that the caller's own record is marked, so the dialog can offer
        /// <em>Assign to me</em>, and no other record is.
        /// </summary>
        [Fact]
        public void Candidates_MarkTheCaller()
        {
            CoreHubFixture.Initialize(nameof(Candidates_MarkTheCaller));
            var caller = AddAccount("Carla Caller");
            AddAccount("Carl Other");

            var json = JsonSerializer.Serialize(AssigneeUsersApi.Candidates("carl", caller.Id), new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            var records = JsonDocument.Parse(json).RootElement.EnumerateArray().ToList();

            Assert.Equal(2, records.Count);
            var own = Assert.Single(records, x => x.TryGetProperty("self", out var self) && self.ValueKind == JsonValueKind.True);
            Assert.Equal(caller.Id.ToString(), own.GetProperty("id").GetString());
        }

        /// <summary>
        /// Verifies that the search narrows the candidates by name or e-mail, ignoring case.
        /// </summary>
        [Fact]
        public void Candidates_NarrowBySearch()
        {
            CoreHubFixture.Initialize(nameof(Candidates_NarrowBySearch));
            AddAccount("Tobias Kraemer");
            AddAccount("Mira Holm");

            Assert.Equal(["Tobias Kraemer"], Names(" TOBI "));
            Assert.Equal(["Mira Holm"], Names("mira.holm@"));
            Assert.Empty(Names("nobody-by-this-name"));
        }

        /// <summary>
        /// Verifies that no assignee clears the assignment, an active account is assigned, and
        /// an id that names no active account keeps the current assignee.
        /// </summary>
        [Fact]
        public void Resolve_ClearsAssignsOrKeeps()
        {
            CoreHubFixture.Initialize(nameof(Resolve_ClearsAssignsOrKeeps));
            var current = AddAccount("Current Assignee").Id;
            var other = AddAccount("Other Person").Id;
            var locked = AddAccount("Locked Person", IdentityState.Locked).Id;

            Assert.Null(ScrumAssignee.Resolve(null, current));
            Assert.Null(ScrumAssignee.Resolve("", current));
            Assert.Equal(other, ScrumAssignee.Resolve(other.ToString(), current));
            Assert.Equal(current, ScrumAssignee.Resolve(locked.ToString(), current));
            Assert.Equal(current, ScrumAssignee.Resolve(Guid.NewGuid().ToString(), current));
            Assert.Equal(current, ScrumAssignee.Resolve("not-an-id", current));
            Assert.Null(ScrumAssignee.Resolve(Guid.Empty.ToString(), null));
        }
    }
}
