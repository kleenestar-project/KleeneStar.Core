using KleeneStar.Core.WebFragment;
using KleeneStar.Core.WebIdentity;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Settings;

namespace KleeneStar.Core.Test.WebIdentity
{
    /// <summary>
    /// Provides unit tests for the access to the administrator account: the required password
    /// change (<see cref="Identity.PasswordChangeRequired"/>, <see cref="PageGuardFragment.MustChangePassword"/>)
    /// and the recovery (<see cref="AdministratorRecovery"/>).
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestAdministratorAccess
    {
        private const string Secret = "initial passphrase";

        /// <summary>
        /// Adds an internal account whose password has to be changed.
        /// </summary>
        /// <param name="userName">The user name.</param>
        /// <returns>The stored account.</returns>
        private static Identity AddRequired(string userName)
        {
            var identity = new Identity
            {
                Name = userName,
                UserName = userName,
                Email = $"{userName}@kleenestar.test",
                State = IdentityState.Active
            };

            CoreHub.IdentityManager.Add(identity);
            ModelHub.SetPasswordHash(identity.Id, IdentityPassword.Hash(identity, Secret), DateTime.UtcNow, changeRequired: true);

            return CoreHub.IdentityManager.GetIdentity(identity.Id);
        }

        /// <summary>
        /// Verifies that the owner's password change clears the requirement, and that neither a
        /// fresh hash of the same password nor an ordinary update of the account does.
        /// </summary>
        [Fact]
        public void PasswordChangeClearsTheRequirementOnly()
        {
            CoreHubFixture.Initialize(nameof(PasswordChangeClearsTheRequirementOnly));

            var alice = AddRequired("alice");

            Assert.True(alice.PasswordChangeRequired);

            // a rehash keeps the mark, and so does a profile save of a copy that carries none
            ModelHub.SetPasswordHash(alice.Id, IdentityPassword.Hash(alice, Secret), alice.PasswordChanged);

            var copy = CoreHub.IdentityManager.GetIdentity(alice.Id);
            copy.PasswordChangeRequired = false;
            copy.Location = "Elsewhere";
            CoreHub.IdentityManager.Update(copy);

            Assert.True(CoreHub.IdentityManager.GetIdentity(alice.Id).PasswordChangeRequired);

            Assert.True(CoreHub.CredentialManager.ChangePassword(alice.Id, Secret, "a passphrase of my own").Succeeded);
            Assert.False(CoreHub.IdentityManager.GetIdentity(alice.Id).PasswordChangeRequired);
        }

        /// <summary>
        /// Verifies that a password set through a reset link clears the requirement.
        /// </summary>
        [Fact]
        public void PasswordResetClearsTheRequirement()
        {
            CoreHubFixture.Initialize(nameof(PasswordResetClearsTheRequirement));

            var bob = AddRequired("bob");

            Assert.True(CoreHub.CredentialManager.IssuePasswordReset(bob.Id, Guid.Empty, out var secret).Succeeded);
            Assert.True(CoreHub.CredentialManager.CompletePasswordReset(secret, "a passphrase of my own").Succeeded);
            Assert.False(CoreHub.IdentityManager.GetIdentity(bob.Id).PasswordChangeRequired);
        }

        /// <summary>
        /// Verifies that a change to the password the account already has is refused and keeps
        /// a required change marked.
        /// </summary>
        [Fact]
        public void PasswordChangeToTheSamePasswordIsRefused()
        {
            CoreHubFixture.Initialize(nameof(PasswordChangeToTheSamePasswordIsRefused));

            var erin = AddRequired("erin");

            var result = CoreHub.CredentialManager.ChangePassword(erin.Id, Secret, Secret);

            Assert.False(result.Succeeded);
            Assert.Equal(global::KleeneStar.Core.WebManager.CredentialOutcome.WeakPassword, result.Outcome);
            Assert.True(CoreHub.IdentityManager.GetIdentity(erin.Id).PasswordChangeRequired);
        }

        /// <summary>
        /// Verifies that a reset link setting the password the account already has spends the
        /// link without clearing a required change, while one setting a new password clears it.
        /// </summary>
        [Fact]
        public void PasswordResetToTheSamePasswordKeepsTheRequirement()
        {
            CoreHubFixture.Initialize(nameof(PasswordResetToTheSamePasswordKeepsTheRequirement));

            var frank = AddRequired("frank");

            Assert.True(CoreHub.CredentialManager.IssuePasswordReset(frank.Id, Guid.Empty, out var same).Succeeded);
            Assert.True(CoreHub.CredentialManager.CompletePasswordReset(same, Secret).Succeeded);
            Assert.True(CoreHub.IdentityManager.GetIdentity(frank.Id).PasswordChangeRequired);
            Assert.Null(CoreHub.CredentialManager.GetPasswordReset(same));

            Assert.True(CoreHub.CredentialManager.IssuePasswordReset(frank.Id, Guid.Empty, out var other).Succeeded);
            Assert.True(CoreHub.CredentialManager.CompletePasswordReset(other, "a passphrase of my own").Succeeded);
            Assert.False(CoreHub.IdentityManager.GetIdentity(frank.Id).PasswordChangeRequired);
        }

        /// <summary>
        /// Verifies that an account that has to change its password is held on the pages that
        /// change it, and nobody else is.
        /// </summary>
        [Fact]
        public void MustChangePasswordHoldsTheFlaggedAccountOnly()
        {
            CoreHubFixture.Initialize(nameof(MustChangePasswordHoldsTheFlaggedAccountOnly));

            var carol = AddRequired("carol");
            var dave = AddRequired("dave");

            Assert.True(CoreHub.CredentialManager.ChangePassword(dave.Id, Secret, "a passphrase of my own").Succeeded);

            var start = typeof(global::KleeneStar.Core.WWW.Index).FullName.ToLowerInvariant();
            var security = typeof(global::KleeneStar.Core.WWW.Profile.Security).FullName.ToLowerInvariant();
            var setPassword = typeof(global::KleeneStar.Core.WWW.SetPassword.Index).FullName.ToLowerInvariant();

            using (CoreHub.SessionManager.BeginIdentity(carol.Id))
            {
                Assert.True(PageGuardFragment.MustChangePassword(start, null));
                Assert.False(PageGuardFragment.MustChangePassword(security, null));
                Assert.False(PageGuardFragment.MustChangePassword(setPassword, null));
            }

            using (CoreHub.SessionManager.BeginIdentity(dave.Id))
            {
                Assert.False(PageGuardFragment.MustChangePassword(start, null));
            }

            using (CoreHub.SessionManager.BeginIdentity(Guid.Empty))
            {
                Assert.False(PageGuardFragment.MustChangePassword(start, null));
            }
        }

        /// <summary>
        /// Verifies that the reset page and its endpoint answer callers who are not signed in:
        /// WebExpress refuses them at every endpoint that does not say so, and a reset link is
        /// opened by nobody - the recovery link by an administrator locked out.
        /// </summary>
        [Fact]
        public void ResetLinkEndpointsArePublic()
        {
            Assert.True(typeof(WebExpress.WebCore.WebEndpoint.IPublicEndpoint).IsAssignableFrom(typeof(global::KleeneStar.Core.WWW.SetPassword.Index)));
            Assert.True(typeof(WebExpress.WebCore.WebEndpoint.IPublicEndpoint).IsAssignableFrom(typeof(global::KleeneStar.Core.WWW.Api._1_.Password.Reset)));
        }

        /// <summary>
        /// Verifies that the recovery does nothing while it is off, and otherwise restores a
        /// disabled administrator and issues a reset link that works, keeping the password.
        /// </summary>
        [Fact]
        public async Task RecoveryRestoresTheAdministratorAndIssuesALink()
        {
            var name = nameof(RecoveryRestoresTheAdministratorAndIssuesALink);

            CoreHubFixture.Initialize(name);

            await using (var db = CoreHubFixture.CreateDbContext(name))
            {
                await KleeneStarDbSeeder.SeedAsync(db, new AdministratorSettings { InitialPassword = Secret });

                db.Identities.Single(x => x.Id == KleeneStarDbSeeder.AdministratorId).State = IdentityState.Disabled;
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            }

            Assert.Null(AdministratorRecovery.Run(new AdministratorSettings(), null, TimeSpan.Zero));
            Assert.Null(AdministratorRecovery.Run(null, null, TimeSpan.Zero));
            Assert.Equal(IdentityState.Disabled, CoreHub.IdentityManager.GetIdentity(KleeneStarDbSeeder.AdministratorId).State);

            var secret = AdministratorRecovery.Run(new AdministratorSettings { RecoverAccess = true }, null, TimeSpan.Zero);

            Assert.NotNull(secret);
            Assert.Equal(IdentityState.Active, CoreHub.IdentityManager.GetIdentity(KleeneStarDbSeeder.AdministratorId).State);
            Assert.Equal(KleeneStarDbSeeder.AdministratorId, CoreHub.CredentialManager.Authenticate(KleeneStarDbSeeder.AdministratorUserName, Secret)?.Id);

            // a second start with the setting still on spends the first link
            var again = AdministratorRecovery.Run(new AdministratorSettings { RecoverAccess = true }, null, TimeSpan.Zero);

            Assert.Null(CoreHub.CredentialManager.GetPasswordReset(secret));
            Assert.True(CoreHub.CredentialManager.CompletePasswordReset(again, "a passphrase of my own").Succeeded);
            Assert.Equal(KleeneStarDbSeeder.AdministratorId, CoreHub.CredentialManager.Authenticate(KleeneStarDbSeeder.AdministratorUserName, "a passphrase of my own")?.Id);
        }
    }
}
