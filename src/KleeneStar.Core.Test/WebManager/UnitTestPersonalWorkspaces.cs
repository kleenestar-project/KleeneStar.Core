using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Model.Entities;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Provides unit tests for <see cref="PersonalWorkspaces"/>: the key and name a personal
    /// workspace is proposed with, its creation, and what its owner and others may do.
    /// </summary>
    /// <remarks>
    /// The owner's rights rest on what the workspace administrator policy carries, which the
    /// fixture cannot resolve (no component registry); only the refusals are asserted here.
    /// </remarks>
    [Collection("NonParallelTests")]
    public class UnitTestPersonalWorkspaces
    {
        private static readonly Guid OwnerId = Guid.Parse("33330000-0000-0000-0000-000000000001");
        private static readonly Guid OtherId = Guid.Parse("33330000-0000-0000-0000-000000000002");
        private static readonly Guid LockedId = Guid.Parse("33330000-0000-0000-0000-000000000003");

        /// <summary>
        /// Seeds an active owner, another active account and a locked account.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        private static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            if (db.Identities.Any(x => x.Id == OwnerId))
            {
                return;
            }

            db.Identities.Add(new Identity { Id = OwnerId, Name = "Alice Engineer", UserName = "alice.engineer", Email = "alice@example.com", PasswordHash = "x" });
            db.Identities.Add(new Identity { Id = OtherId, Name = "Bob", UserName = "bob", Email = "bob@example.com", PasswordHash = "x" });
            db.Identities.Add(new Identity { Id = LockedId, Name = "Locked", UserName = "locked", Email = "locked@example.com", PasswordHash = "x", State = IdentityState.Locked });

            db.SaveChanges();
        }

        /// <summary>
        /// Verifies that the key is the user name where it fits a workspace key, and a cleaned,
        /// shortened form of it otherwise.
        /// </summary>
        /// <param name="userName">The user name.</param>
        /// <param name="expected">The proposed key.</param>
        [Theory]
        [InlineData("alice", "alice")]
        [InlineData("Bob-2", "Bob-2")]
        [InlineData("alice.engineer", "alice-engi")]
        [InlineData("max__mustermann", "max-muster")]
        [InlineData(".x.", "ux")]
        [InlineData("", "u0")]
        public void ProposedKeyFollowsTheUserName(string userName, string expected)
        {
            // act
            var key = PersonalWorkspaces.ProposeKey(userName, _ => false);

            // validation
            Assert.Equal(expected, key);
            Assert.Matches("^[a-zA-Z0-9-]{2,10}$", key);
        }

        /// <summary>
        /// Verifies that a reserved or taken key gets a number, within the length of a key.
        /// </summary>
        [Fact]
        public void ProposedKeyAvoidsReservedAndTakenKeys()
        {
            // act
            var reserved = PersonalWorkspaces.ProposeKey("admin", x => WorkspaceManager.ReservedWorkspaceKeys.Contains(x.ToLowerInvariant()));
            var taken = PersonalWorkspaces.ProposeKey("alexander1", x => x is "alexander1" or "alexander2");

            // validation
            Assert.Equal("admin2", reserved);
            Assert.Equal("alexander3", taken);
        }

        /// <summary>
        /// Verifies that the name is the display name, followed by the user name where another
        /// workspace already carries it.
        /// </summary>
        [Fact]
        public void ProposedNameAvoidsTakenNames()
        {
            // arrange
            var identity = new Identity { Name = "Alice", UserName = "alice" };

            // act
            var free = PersonalWorkspaces.ProposeName(identity, _ => false);
            var taken = PersonalWorkspaces.ProposeName(identity, x => x == "Alice");
            var both = PersonalWorkspaces.ProposeName(identity, x => x is "Alice" or "Alice (alice)");

            // validation
            Assert.Equal("Alice", free);
            Assert.Equal("Alice (alice)", taken);
            Assert.Equal("Alice (alice) 2", both);
        }

        /// <summary>
        /// Verifies that the personal workspace is created once, keyed by the user name and
        /// owned by the account, and that a second request finds the same one.
        /// </summary>
        [Fact]
        public void CreateIsIdempotentAndOwned()
        {
            // arrange
            Seed(nameof(CreateIsIdempotentAndOwned));

            // act
            var before = PersonalWorkspaces.Of(OwnerId);
            var created = PersonalWorkspaces.Create(OwnerId);
            var again = PersonalWorkspaces.Create(OwnerId);

            // validation
            Assert.Null(before);
            Assert.NotNull(created);
            Assert.Equal(OwnerId, created.OwnerId);
            Assert.True(created.Personal);
            Assert.Equal("alice-engi", created.Key);
            Assert.Equal("Alice Engineer", created.Name);
            Assert.Equal(created.Id, again.Id);
            Assert.Equal(created.Id, PersonalWorkspaces.Of(OwnerId)?.Id);
            Assert.Single(CoreHub.WorkspaceManager.GetWorkspaces(new WebExpress.WebIndex.Queries.Query<Workspace>().Where(x => x.OwnerId == OwnerId)));
        }

        /// <summary>
        /// Verifies that a locked account or nobody gets no personal workspace.
        /// </summary>
        [Fact]
        public void CreateRefusesInactiveAccountsAndNobody()
        {
            // arrange
            Seed(nameof(CreateRefusesInactiveAccountsAndNobody));

            // act
            var locked = PersonalWorkspaces.Create(LockedId);
            var nobody = PersonalWorkspaces.Create(Guid.Empty);

            // validation
            Assert.Null(locked);
            Assert.Null(nobody);
            Assert.Null(PersonalWorkspaces.Of(LockedId));
        }

        /// <summary>
        /// Verifies that another account cannot administer somebody's personal workspace: the
        /// workspace carries profiles, so the chain is enforced, and the owner rule names the
        /// owner alone.
        /// </summary>
        [Fact]
        public void AnotherAccountCannotAdministerThePersonalWorkspace()
        {
            // arrange
            Seed(nameof(AnotherAccountCannotAdministerThePersonalWorkspace));
            var workspace = PersonalWorkspaces.Create(OwnerId);
            var chain = new[] { new PermissionResource(PermissionScope.Workspace, workspace.Id.ToString()) };

            // act
            var update = CoreHub.PermissionManager.IsGranted(OtherId, typeof(WorkspaceUpdatePermission), chain);
            var profiles = CoreHub.PermissionManager.IsGranted(OtherId, typeof(WorkspaceManageProfilesPermission), chain);
            var refused = CoreHub.PermissionManager.GetRefusedWorkspaceIds(OtherId, typeof(WorkspaceUpdatePermission));

            // validation
            Assert.False(update);
            Assert.False(profiles);
            Assert.Contains(workspace.Id, refused);
        }

        /// <summary>
        /// Verifies that the endpoint refuses a visitor and answers the proposal to an account.
        /// </summary>
        [Fact]
        public void EndpointActsForTheSignedInAccountOnly()
        {
            // arrange
            Seed(nameof(EndpointActsForTheSignedInAccountOnly));
            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.Workspaces.Personal();

            // act
            var visitor = endpoint.Retrieve(null);
            var visitorCreate = endpoint.Create(null);
            IResponse proposal;

            using (CoreHub.SessionManager.BeginIdentity(OtherId))
            {
                proposal = endpoint.Retrieve(null);
            }

            // validation
            Assert.IsType<ResponseForbidden>(visitor);
            Assert.IsType<ResponseForbidden>(visitorCreate);
            Assert.IsType<ResponseOK>(proposal);
            Assert.Null(PersonalWorkspaces.Of(OtherId));
        }
    }
}
