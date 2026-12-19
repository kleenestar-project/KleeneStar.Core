using KleeneStar.Core.Test;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Linq;

namespace KleeneStar.Core.Test.WebManager
{
    /// <summary>
    /// Provides unit tests for <see cref="KleeneStar.Core.WebManager.SavedSearchManager"/> —
    /// the per-identity saved-search CRUD plus the recency and favorite helpers.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestSavedSearchManager
    {
        private static readonly Guid OwnerId = Guid.Parse("BB223344-5566-7788-99AA-BBCCDDEEFF00");
        private static readonly Guid OtherOwnerId = Guid.Parse("CC334455-6677-8899-AABB-CCDDEEFF0011");

        /// <summary>
        /// Initializes the hub and seeds the owning identity.
        /// </summary>
        /// <param name="connectionString">The per-test in-memory database name.</param>
        private static void Seed(string connectionString)
        {
            CoreHubFixture.Initialize(connectionString);

            using var db = CoreHubFixture.CreateDbContext(connectionString);

            if (!db.Identities.Any(x => x.Id == OwnerId))
            {
                db.Identities.Add(new Identity
                {
                    Id = OwnerId,
                    Name = "Saved Search Owner",
                    Email = "owner@kleenestar.test",
                    PasswordHash = "$seed$v1$test"
                });
            }

            db.SaveChanges();
        }

        /// <summary>
        /// Builds an active saved search owned by <see cref="OwnerId"/>.
        /// </summary>
        /// <param name="name">The display name.</param>
        /// <param name="favorite">Whether the search is a favorite.</param>
        /// <param name="lastUsedHoursAgo">How long ago the search was last used.</param>
        /// <returns>The saved search.</returns>
        private static SavedSearch New(string name, bool favorite, int lastUsedHoursAgo)
        {
            return new SavedSearch(Guid.NewGuid())
            {
                Name = name,
                Query = "Summary ~ \"x\"",
                OwnerId = OwnerId,
                Favorite = favorite,
                State = SavedSearchState.Active,
                LastUsed = DateTime.UtcNow.AddHours(-lastUsedHoursAgo)
            };
        }

        /// <summary>
        /// Verifies that an added saved search is returned by <c>GetForOwner</c> and not for a
        /// different owner.
        /// </summary>
        [Fact]
        public void Add_Then_GetForOwner_IsScopedToOwner()
        {
            Seed(nameof(Add_Then_GetForOwner_IsScopedToOwner));

            CoreHub.SavedSearchManager.Add(New("Alpha", favorite: false, lastUsedHoursAgo: 1));

            Assert.Single(CoreHub.SavedSearchManager.GetForOwner(OwnerId));
            Assert.Empty(CoreHub.SavedSearchManager.GetForOwner(OtherOwnerId));
        }

        /// <summary>
        /// Verifies that <c>GetForOwner</c> orders favorite searches before the others.
        /// </summary>
        [Fact]
        public void GetForOwner_OrdersFavoritesFirst()
        {
            Seed(nameof(GetForOwner_OrdersFavoritesFirst));

            CoreHub.SavedSearchManager.Add(New("Zebra", favorite: false, lastUsedHoursAgo: 1));
            CoreHub.SavedSearchManager.Add(New("Apple", favorite: true, lastUsedHoursAgo: 2));

            var result = CoreHub.SavedSearchManager.GetForOwner(OwnerId);

            Assert.Equal("Apple", result[0].Name);
            Assert.True(result[0].Favorite);
            Assert.Equal("Zebra", result[1].Name);
        }

        /// <summary>
        /// Verifies that <c>GetRecent</c> orders by most-recently used first and honours the limit.
        /// </summary>
        [Fact]
        public void GetRecent_OrdersByLastUsedAndLimits()
        {
            Seed(nameof(GetRecent_OrdersByLastUsedAndLimits));

            CoreHub.SavedSearchManager.Add(New("Old", favorite: false, lastUsedHoursAgo: 100));
            CoreHub.SavedSearchManager.Add(New("Fresh", favorite: false, lastUsedHoursAgo: 1));

            var recent = CoreHub.SavedSearchManager.GetRecent(OwnerId, 1);

            Assert.Single(recent);
            Assert.Equal("Fresh", recent[0].Name);
        }

        /// <summary>
        /// Verifies that <c>SetFavorite</c> persists the new favorite flag.
        /// </summary>
        [Fact]
        public void SetFavorite_TogglesFlag()
        {
            Seed(nameof(SetFavorite_TogglesFlag));

            var item = New("Favorite me", favorite: false, lastUsedHoursAgo: 1);
            CoreHub.SavedSearchManager.Add(item);

            CoreHub.SavedSearchManager.SetFavorite(item.Id, true);

            Assert.True(CoreHub.SavedSearchManager.GetSavedSearch(item.Id).Favorite);
        }

        /// <summary>
        /// Verifies that <c>SetColumns</c> stores the layout and that a blank one clears it.
        /// </summary>
        [Fact]
        public void SetColumns_StoresAndClearsTheLayout()
        {
            Seed(nameof(SetColumns_StoresAndClearsTheLayout));

            var item = New("Columns", favorite: false, lastUsedHoursAgo: 1);
            CoreHub.SavedSearchManager.Add(item);

            CoreHub.SavedSearchManager.SetColumns(item.Id, "[{\"id\":\"summary\"}]");
            Assert.Equal("[{\"id\":\"summary\"}]", CoreHub.SavedSearchManager.GetSavedSearch(item.Id).Columns);

            CoreHub.SavedSearchManager.SetColumns(item.Id, " ");
            Assert.Null(CoreHub.SavedSearchManager.GetSavedSearch(item.Id).Columns);
        }

        /// <summary>
        /// Verifies that <c>RecordUse</c> advances the <c>LastUsed</c> timestamp.
        /// </summary>
        [Fact]
        public void RecordUse_AdvancesLastUsed()
        {
            Seed(nameof(RecordUse_AdvancesLastUsed));

            var item = New("Run me", favorite: false, lastUsedHoursAgo: 48);
            CoreHub.SavedSearchManager.Add(item);
            var before = CoreHub.SavedSearchManager.GetSavedSearch(item.Id).LastUsed;

            CoreHub.SavedSearchManager.RecordUse(item.Id);

            var after = CoreHub.SavedSearchManager.GetSavedSearch(item.Id).LastUsed;
            Assert.True(after > before);
        }

        /// <summary>
        /// Verifies that removing a saved search soft-deletes it: it stops being surfaced by
        /// <c>GetForOwner</c> while the row is retained with state <c>Deleted</c>.
        /// </summary>
        [Fact]
        public void Remove_SoftDeletesSavedSearch()
        {
            Seed(nameof(Remove_SoftDeletesSavedSearch));

            var item = New("Delete me", favorite: false, lastUsedHoursAgo: 1);
            CoreHub.SavedSearchManager.Add(item);

            CoreHub.SavedSearchManager.Remove(item.Id);

            Assert.Empty(CoreHub.SavedSearchManager.GetForOwner(OwnerId));

            var soft = CoreHub.SavedSearchManager.GetSavedSearch(item.Id);
            Assert.NotNull(soft);
            Assert.Equal(SavedSearchState.Deleted, soft.State);
        }

        /// <summary>
        /// Verifies that the owner holds every saved-search permission on their own search,
        /// without any grant.
        /// </summary>
        [Fact]
        public void IsGranted_OwnerMayDoEverything()
        {
            Seed(nameof(IsGranted_OwnerMayDoEverything));

            var item = New("Mine", favorite: false, lastUsedHoursAgo: 1);
            CoreHub.SavedSearchManager.Add(item);

            Assert.True(CoreHub.SavedSearchManager.IsGranted(item, OwnerId, typeof(SavedSearchReadPermission)));
            Assert.True(CoreHub.SavedSearchManager.IsGranted(item, OwnerId, typeof(SavedSearchUpdatePermission)));
            Assert.True(CoreHub.SavedSearchManager.IsGranted(item, OwnerId, typeof(SavedSearchDeletePermission)));
        }

        /// <summary>
        /// Verifies that a saved search nobody shared is private: another identity is refused
        /// even reading it - the opposite of an unadministered workspace, which is open.
        /// </summary>
        [Fact]
        public void IsGranted_UnsharedSearchIsPrivate()
        {
            Seed(nameof(IsGranted_UnsharedSearchIsPrivate));

            var item = New("Private", favorite: false, lastUsedHoursAgo: 1);
            CoreHub.SavedSearchManager.Add(item);

            Assert.False(CoreHub.SavedSearchManager.IsGranted(item, OtherOwnerId, typeof(SavedSearchReadPermission)));
            Assert.False(CoreHub.SavedSearchManager.IsGranted(item, OtherOwnerId, typeof(SavedSearchUpdatePermission)));
            Assert.Empty(CoreHub.SavedSearchManager.GetSharedWith(OtherOwnerId));
        }

        /// <summary>
        /// Verifies that nobody (<see cref="Guid.Empty"/>) and a deleted saved search are
        /// refused, the owner included.
        /// </summary>
        [Fact]
        public void IsGranted_RefusesNobodyAndDeletedSearches()
        {
            Seed(nameof(IsGranted_RefusesNobodyAndDeletedSearches));

            var item = New("Gone", favorite: false, lastUsedHoursAgo: 1);
            CoreHub.SavedSearchManager.Add(item);

            Assert.False(CoreHub.SavedSearchManager.IsGranted(item, Guid.Empty, typeof(SavedSearchReadPermission)));

            CoreHub.SavedSearchManager.Remove(item.Id);
            var deleted = CoreHub.SavedSearchManager.GetSavedSearch(item.Id);

            Assert.False(CoreHub.SavedSearchManager.IsGranted(deleted, OwnerId, typeof(SavedSearchReadPermission)));
        }

        /// <summary>
        /// Verifies that a saved search knows no grants: a permission assignment left over on the
        /// former <c>savedsearch</c> scope shares nothing - sharing is the view and edit lists
        /// alone - and the owner never finds their own search among the shared ones.
        /// </summary>
        [Fact]
        public void GetSharedWith_IgnoresGrants()
        {
            Seed(nameof(GetSharedWith_IgnoresGrants));

            var item = New("Granted", favorite: false, lastUsedHoursAgo: 1);
            CoreHub.SavedSearchManager.Add(item);

            // written directly: Assign refuses a policy the fixture's empty registry does not know
            ModelHub.Add(new PermissionAssignment(Guid.NewGuid())
            {
                Scope = "savedsearch",
                ScopeId = item.Id.ToString(),
                GroupId = Group.AuthenticatedId,
                Policy = "savedsearch_view_policy",
                Created = DateTime.UtcNow
            });

            Assert.Empty(CoreHub.SavedSearchManager.GetSharedWith(OwnerId));
            Assert.Empty(CoreHub.SavedSearchManager.GetSharedWith(OtherOwnerId));
            Assert.False(CoreHub.SavedSearchManager.IsGranted(item, OtherOwnerId, typeof(SavedSearchReadPermission)));
        }
        /// <summary>
        /// Verifies that the share list of the dialog's Share tab lets the named account see and
        /// run the saved search - and nothing more: changing and deleting it still need a grant,
        /// and an account not on the list sees nothing.
        /// </summary>
        [Fact]
        public void SharedWith_GrantsReadingToTheListedAccountOnly()
        {
            Seed(nameof(SharedWith_GrantsReadingToTheListedAccountOnly));

            var strangerId = Guid.NewGuid();

            using (var db = CoreHubFixture.CreateDbContext(nameof(SharedWith_GrantsReadingToTheListedAccountOnly)))
            {
                db.Identities.Add(new Identity { Id = OtherOwnerId, Name = "Colleague", Email = "colleague@kleenestar.test", PasswordHash = "$seed$v1$test", State = IdentityState.Active });
                db.Identities.Add(new Identity { Id = strangerId, Name = "Stranger", Email = "stranger@kleenestar.test", PasswordHash = "$seed$v1$test", State = IdentityState.Active });
                db.SaveChanges();
            }

            var item = New("Shared", favorite: false, lastUsedHoursAgo: 1);
            item.SharedWith = [OtherOwnerId];
            CoreHub.SavedSearchManager.Add(item);

            var stored = CoreHub.SavedSearchManager.GetSavedSearch(item.Id);

            Assert.Equal([OtherOwnerId], stored.SharedWith);
            Assert.Contains(item.Id, CoreHub.SavedSearchManager.GetSharedIds(OtherOwnerId));
            Assert.Contains(CoreHub.SavedSearchManager.GetSharedWith(OtherOwnerId), x => x.Id == item.Id);
            Assert.True(CoreHub.SavedSearchManager.IsGranted(stored, OtherOwnerId, typeof(SavedSearchReadPermission)));
            Assert.False(CoreHub.SavedSearchManager.IsGranted(stored, OtherOwnerId, typeof(SavedSearchUpdatePermission)));
            Assert.False(CoreHub.SavedSearchManager.IsGranted(stored, OtherOwnerId, typeof(SavedSearchDeletePermission)));

            Assert.DoesNotContain(item.Id, CoreHub.SavedSearchManager.GetSharedIds(strangerId));
            Assert.False(CoreHub.SavedSearchManager.IsGranted(stored, strangerId, typeof(SavedSearchReadPermission)));

            // the owner's own search is never among what is shared with them
            Assert.DoesNotContain(item.Id, CoreHub.SavedSearchManager.GetSharedIds(OwnerId));
        }

        /// <summary>
        /// Verifies that the recipients a dialog submits are cleaned: the owner, the anonymous
        /// group, unknown ids and duplicates are dropped, the signed-in group is kept.
        /// </summary>
        [Fact]
        public void ShareRecipients_KeepsKnownRecipientsOnly()
        {
            Seed(nameof(ShareRecipients_KeepsKnownRecipientsOnly));

            var recipients = ShareRecipients.Recipients(
                [OwnerId, Group.AnonymousId, Guid.NewGuid(), Group.AuthenticatedId, Group.AuthenticatedId, Guid.Empty],
                OwnerId);

            Assert.Equal([Group.AuthenticatedId], recipients);
        }
        /// <summary>
        /// Verifies that a saved search shared with a group reaches its active members only, for
        /// reading alone; once the group is disabled the share ends. The signed-in group shares
        /// with every active account.
        /// </summary>
        [Fact]
        public void SharedWith_Group_ReachesItsMembers()
        {
            const string database = nameof(SharedWith_Group_ReachesItsMembers);
            Seed(database);

            var teamId = Guid.NewGuid();
            var outsiderId = Guid.NewGuid();

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                var member = new Identity { Id = OtherOwnerId, Name = "Member", Email = "member@kleenestar.test", PasswordHash = "$seed$v1$test", State = IdentityState.Active };
                db.Identities.Add(member);
                db.Identities.Add(new Identity { Id = outsiderId, Name = "Outsider", Email = "outsider@kleenestar.test", PasswordHash = "$seed$v1$test", State = IdentityState.Active });
                db.Groups.Add(new Group
                {
                    Id = teamId,
                    Name = "Search Team",
                    State = GroupState.Active,
                    GroupMemberships = [new IdentityGroupMembership { Identity = member }]
                });
                db.SaveChanges();
            }

            var team = New("Team search", favorite: false, lastUsedHoursAgo: 1);
            team.SharedWith = ShareRecipients.Recipients([teamId], OwnerId);
            CoreHub.SavedSearchManager.Add(team);

            var everyone = New("Everyone search", favorite: false, lastUsedHoursAgo: 1);
            everyone.SharedWith = [Group.AuthenticatedId];
            CoreHub.SavedSearchManager.Add(everyone);

            var stored = CoreHub.SavedSearchManager.GetSavedSearch(team.Id);

            Assert.Equal([teamId], stored.SharedWith);
            Assert.Contains(team.Id, CoreHub.SavedSearchManager.GetSharedIds(OtherOwnerId));
            Assert.True(CoreHub.SavedSearchManager.IsGranted(stored, OtherOwnerId, typeof(SavedSearchReadPermission)));
            Assert.False(CoreHub.SavedSearchManager.IsGranted(stored, OtherOwnerId, typeof(SavedSearchUpdatePermission)));
            Assert.DoesNotContain(team.Id, CoreHub.SavedSearchManager.GetSharedIds(outsiderId));

            Assert.Contains(everyone.Id, CoreHub.SavedSearchManager.GetSharedIds(outsiderId));
            Assert.Contains(everyone.Id, CoreHub.SavedSearchManager.GetSharedIds(OtherOwnerId));
            Assert.DoesNotContain(everyone.Id, CoreHub.SavedSearchManager.GetSharedIds(Guid.Empty));

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Groups.Single(x => x.Id == teamId).State = GroupState.Disabled;
                db.SaveChanges();
            }

            Assert.DoesNotContain(team.Id, CoreHub.SavedSearchManager.GetSharedIds(OtherOwnerId));
        }

        /// <summary>
        /// Verifies that the edit list lets its recipient change the saved search and - since
        /// editing includes viewing - see and run it, but not delete it or share it further;
        /// the view list alone lets nobody change it.
        /// </summary>
        [Fact]
        public void SharedEditWith_GrantsChangingAndViewing()
        {
            const string database = nameof(SharedEditWith_GrantsChangingAndViewing);
            Seed(database);

            var viewerId = Guid.NewGuid();

            using (var db = CoreHubFixture.CreateDbContext(database))
            {
                db.Identities.Add(new Identity { Id = OtherOwnerId, Name = "Editor", Email = "editor@kleenestar.test", PasswordHash = "$seed$v1$test", State = IdentityState.Active });
                db.Identities.Add(new Identity { Id = viewerId, Name = "Viewer", Email = "viewer@kleenestar.test", PasswordHash = "$seed$v1$test", State = IdentityState.Active });
                db.SaveChanges();
            }

            var item = New("Edited together", favorite: false, lastUsedHoursAgo: 1);
            (item.SharedWith, item.SharedEditWith) = ShareRecipients.Split([viewerId, OtherOwnerId], [OtherOwnerId], OwnerId);
            CoreHub.SavedSearchManager.Add(item);

            var stored = CoreHub.SavedSearchManager.GetSavedSearch(item.Id);

            // an editor is kept out of the view list: editing includes viewing
            Assert.Equal([viewerId], stored.SharedWith);
            Assert.Equal([OtherOwnerId], stored.SharedEditWith);

            Assert.Contains(item.Id, CoreHub.SavedSearchManager.GetSharedIds(OtherOwnerId));
            Assert.True(CoreHub.SavedSearchManager.IsGranted(stored, OtherOwnerId, typeof(SavedSearchReadPermission)));
            Assert.True(CoreHub.SavedSearchManager.IsGranted(stored, OtherOwnerId, typeof(SavedSearchUpdatePermission)));
            Assert.False(CoreHub.SavedSearchManager.IsGranted(stored, OtherOwnerId, typeof(SavedSearchDeletePermission)));

            Assert.True(CoreHub.SavedSearchManager.IsGranted(stored, viewerId, typeof(SavedSearchReadPermission)));
            Assert.False(CoreHub.SavedSearchManager.IsGranted(stored, viewerId, typeof(SavedSearchUpdatePermission)));
        }
    }
}
