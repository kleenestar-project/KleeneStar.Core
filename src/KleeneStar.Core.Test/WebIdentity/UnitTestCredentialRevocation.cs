using KleeneStar.Core.WebIdentity;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using WebExpress.WebCore.WebIdentity;
using Identity = KleeneStar.Model.Entities.Identity;

namespace KleeneStar.Core.Test.WebIdentity
{
    /// <summary>
    /// Tests that locking or disabling an account ends its sessions and access tokens for good,
    /// whoever changes the state.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestCredentialRevocation
    {
        private static readonly TimeSpan _lifetime = TimeSpan.FromDays(7);

        /// <summary>
        /// The listed sessions and tokens of the account end with its state, those of others stay.
        /// </summary>
        /// <param name="state">The state.</param>
        [Theory]
        [InlineData(IdentityState.Disabled)]
        [InlineData(IdentityState.Locked)]
        public void LeavingActiveEndsSessionsAndTokens(IdentityState state)
        {
            CoreHubFixture.Initialize(nameof(LeavingActiveEndsSessionsAndTokens) + state);

            Guid max = Account("max"), erika = Account("erika");
            var sessions = 0;
            var tokens = 0;

            CoreHub.IdentitySessionManager.IdentitySessionRemoved += (_, _) => sessions++;
            CoreHub.AccessTokenManager.AccessTokenUpdated += (_, _) => tokens++;

            SetState(max, state);

            Assert.Empty(CoreHub.IdentitySessionManager.GetSessions(max));
            Assert.True(Assert.Single(CoreHub.AccessTokenManager.GetAccessTokens(max)).Revoked);
            Assert.NotNull(CoreHub.IdentityManager.GetIdentity(max).CredentialsRevoked);

            Assert.Single(CoreHub.IdentitySessionManager.GetSessions(erika));
            Assert.False(Assert.Single(CoreHub.AccessTokenManager.GetAccessTokens(erika)).Revoked);
            Assert.Null(CoreHub.IdentityManager.GetIdentity(erika).CredentialsRevoked);

            // each is raised once, which is what the audit log records
            Assert.Equal((1, 1), (sessions, tokens));
        }

        /// <summary>
        /// A change that leaves the account active ends nothing.
        /// </summary>
        [Fact]
        public void OtherChangesEndNothing()
        {
            CoreHubFixture.Initialize(nameof(OtherChangesEndNothing));

            var max = Account("max");
            var account = CoreHub.IdentityManager.GetIdentity(max);

            account.Position = "Clerk";

            // the mark is written with the state, never taken from a caller
            account.CredentialsRevoked = DateTime.UtcNow;
            CoreHub.IdentityManager.Update(account);

            Assert.Single(CoreHub.IdentitySessionManager.GetSessions(max));
            Assert.False(Assert.Single(CoreHub.AccessTokenManager.GetAccessTokens(max)).Revoked);
            Assert.Null(CoreHub.IdentityManager.GetIdentity(max).CredentialsRevoked);
        }

        /// <summary>
        /// A sign-in no list knew when the account was disabled stays void after it is activated
        /// again, also with a token renewed since; a new sign-in is accepted.
        /// </summary>
        [Fact]
        public void UnlistedSignInDoesNotComeBackWithTheAccount()
        {
            CoreHubFixture.Initialize(nameof(UnlistedSignInDoesNotComeBackWithTheAccount));

            var max = Account("max");
            var before = DateTimeOffset.UtcNow.AddHours(-1);

            Assert.True(Accepts(max, before, before));

            SetState(max, IdentityState.Disabled);
            Assert.False(Accepts(max, before, before));

            SetState(max, IdentityState.Active);

            var after = DateTimeOffset.UtcNow.AddSeconds(2);

            Assert.False(Accepts(max, before, before));
            Assert.False(Accepts(max, after, before));
            Assert.True(Accepts(max, after, after));

            // disabled once more, the newer sign-in is void as well
            SetState(max, IdentityState.Disabled);
            SetState(max, IdentityState.Active);
            Assert.False(Accepts(max, before, before));
        }

        /// <summary>
        /// A personal access token issued before is refused by its age alone, also when revoking
        /// its row failed.
        /// </summary>
        [Fact]
        public void PersonalTokenIsRefusedByItsAge()
        {
            CoreHubFixture.Initialize(nameof(PersonalTokenIsRefusedByItsAge));

            var max = Account("max");
            var issued = DateTimeOffset.UtcNow.AddHours(-1);

            Assert.True(Accepts(max, issued, null));

            SetState(max, IdentityState.Disabled);
            SetState(max, IdentityState.Active);

            var token = CoreHub.AccessTokenManager.GetAccessTokens(max).Single();

            token.Revoked = false;
            ModelHub.Update(token);

            Assert.False(Accepts(max, issued, null));
            Assert.True(Accepts(max, DateTimeOffset.UtcNow.AddSeconds(2), null));
        }

        /// <summary>
        /// An account disabled before this rule existed loses what it was signed in with when it is
        /// activated.
        /// </summary>
        [Fact]
        public void ActivatingAnAccountDisabledEarlierVoidsItsCredentials()
        {
            CoreHubFixture.Initialize(nameof(ActivatingAnAccountDisabledEarlierVoidsItsCredentials));

            var account = new Identity { Name = "Old", UserName = "old", Email = "old@example.com", State = IdentityState.Disabled };

            CoreHub.IdentityManager.Add(account);
            Assert.Null(CoreHub.IdentityManager.GetIdentity(account.Id).CredentialsRevoked);

            SetState(account.Id, IdentityState.Active);

            var before = DateTimeOffset.UtcNow.AddHours(-1);

            Assert.False(Accepts(account.Id, before, before));
        }

        /// <summary>
        /// Creates an account with a session and an access token.
        /// </summary>
        /// <param name="userName">The user name.</param>
        /// <returns>The id.</returns>
        private static Guid Account(string userName)
        {
            var account = new Identity { Name = userName, UserName = userName, Email = userName + "@example.com", State = IdentityState.Active };

            CoreHub.IdentityManager.Add(account);
            ModelHub.TouchIdentitySession(new IdentitySession { OwnerId = account.Id, GrantId = "listed-" + account.Id, Device = "Windows", Expires = DateTime.UtcNow.AddDays(7), Created = DateTime.UtcNow, LastActive = DateTime.UtcNow });
            ModelHub.Add(new AccessToken { OwnerId = account.Id, Name = "ci", Prefix = "eyJ", TokenId = "jti-" + account.Id, Scopes = "read:tickets", Expires = DateTime.UtcNow.AddDays(30) });

            return account.Id;
        }

        /// <summary>
        /// Changes the state of an account the way every surface does.
        /// </summary>
        /// <param name="id">The account.</param>
        /// <param name="state">The state.</param>
        private static void SetState(Guid id, IdentityState state)
        {
            var account = CoreHub.IdentityManager.GetIdentity(id);

            account.State = state;
            CoreHub.IdentityManager.Update(account);
        }

        /// <summary>
        /// Asks whether a credential may act.
        /// </summary>
        /// <param name="id">The account.</param>
        /// <param name="issued">When the token was issued.</param>
        /// <param name="signedIn">When its sign-in began, or <see langword="null"/> for a personal
        /// access token.</param>
        /// <returns><see langword="true"/> when it may.</returns>
        private static bool Accepts(Guid id, DateTimeOffset issued, DateTimeOffset? signedIn)
        {
            return CoreHub.SessionManager.Accepts(SessionCredential.From(new IdentityValidationContext
            {
                Identity = CoreHub.IdentityManager.GetIdentity(id),
                Grant = signedIn is { } begin ? "unlisted-" + begin.Ticks : null,
                TokenUse = signedIn is null ? "pat" : "access",
                TokenId = "jti-" + id,
                IssuedAt = issued,
                ExpiresAt = issued.AddHours(2),
                GrantExpiresAt = signedIn + _lifetime
            }), null);
        }
    }
}
