using KleeneStar.Core.WebIdentity;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using WebExpress.WebCore.WebElevation;
using WebExpress.WebCore.WebIdentity;
using Identity = KleeneStar.Model.Entities.Identity;

namespace KleeneStar.Core.Test.WebIdentity
{
    /// <summary>
    /// Provides unit tests for <see cref="AccountPasswordElevationVerifier"/>: the password a
    /// privileged action asks for again is checked through the account's authentication
    /// source, for the account that signed in only.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestAccountPasswordElevationVerifier
    {
        private const string Secret = "correct horse battery";

        /// <summary>
        /// A stand-in for an external source: an identity provider the browser is sent to
        /// (<see cref="AcceptsPassword"/> false) or a directory that checks passwords itself.
        /// </summary>
        private sealed class ExternalSource(string key, bool acceptsPassword) : IAuthenticationSource
        {
            public string Key => key;
            public string Name => key;
            public int Order => 100;
            public bool IsExternal => true;
            public bool AcceptsPassword => acceptsPassword;
            public bool Provisions => false;
            public bool VerifyPassword(Identity account, string password) => password == "directory-password";
        }

        /// <summary>
        /// Adds an account carrying the supplied password.
        /// </summary>
        private static Identity Add(string userName, string password = Secret, IdentityState state = IdentityState.Active, string source = null)
        {
            var identity = new Identity
            {
                Name = userName,
                UserName = userName,
                Email = $"{userName}@kleenestar.test",
                State = state,
                AuthenticationSource = source
            };

            CoreHub.IdentityManager.Add(identity);

            if (password is not null)
            {
                ModelHub.SetPasswordHash(identity.Id, IdentityPassword.Hash(identity, password), DateTime.UtcNow);
            }

            return CoreHub.IdentityManager.GetIdentity(identity.Id);
        }

        /// <summary>
        /// Builds what the elevation manager asks the verifier about.
        /// </summary>
        private static ElevationVerificationContext Context(IIdentity identity)
        {
            return new ElevationVerificationContext { Identity = identity };
        }

        /// <summary>
        /// Builds a proof carrying a password.
        /// </summary>
        private static Dictionary<string, string> Proof(string password)
        {
            return new Dictionary<string, string> { [PasswordElevationVerifier.PasswordField] = password };
        }

        /// <summary>
        /// The verifier takes the framework's password method over, at the credential level.
        /// </summary>
        [Fact]
        public void ReplacesTheFrameworkPasswordMethod()
        {
            var verifier = new AccountPasswordElevationVerifier();

            Assert.Equal(PasswordElevationVerifier.MethodId, verifier.Method);
            Assert.Equal(ElevationAssurance.Credential, verifier.Assurance);
            Assert.Equal([PasswordElevationVerifier.PasswordField], verifier.Fields.Select(x => x.Name));
        }

        /// <summary>
        /// An internal account confirms with its own password and with nothing else.
        /// </summary>
        [Fact]
        public void Internal_ChecksThePassword()
        {
            CoreHubFixture.Initialize(nameof(UnitTestAccountPasswordElevationVerifier) + nameof(Internal_ChecksThePassword));

            var alice = Add("alice");
            var bob = Add("bob", "another password");
            var verifier = new AccountPasswordElevationVerifier();

            Assert.True(verifier.CanVerify(Context(alice)));
            Assert.True(verifier.Verify(Context(alice), Proof(Secret)));
            Assert.False(verifier.Verify(Context(alice), Proof("wrong password")));
            Assert.False(verifier.Verify(Context(alice), Proof("")));
            Assert.False(verifier.Verify(Context(alice), Proof(new string('x', 257))));
            Assert.False(verifier.Verify(Context(alice), new Dictionary<string, string>()));
            Assert.False(verifier.Verify(Context(alice), null));

            // somebody else's password confirms nothing
            Assert.False(verifier.Verify(Context(alice), Proof("another password")));
            Assert.True(verifier.Verify(Context(bob), Proof("another password")));
        }

        /// <summary>
        /// Nobody, an unknown account and an inactive one are not served.
        /// </summary>
        [Fact]
        public void RefusesNobodyUnknownAndInactiveAccounts()
        {
            CoreHubFixture.Initialize(nameof(UnitTestAccountPasswordElevationVerifier) + nameof(RefusesNobodyUnknownAndInactiveAccounts));

            var locked = Add("locked", state: IdentityState.Locked);
            var unknown = new Identity(Guid.NewGuid()) { Name = "ghost", UserName = "ghost" };
            var nobody = new Identity(Guid.Empty) { Name = "nobody", UserName = "nobody" };
            var verifier = new AccountPasswordElevationVerifier();

            foreach (var identity in new IIdentity[] { locked, unknown, nobody, null })
            {
                Assert.False(verifier.CanVerify(Context(identity)));
                Assert.False(verifier.Verify(Context(identity), Proof(Secret)));
            }

            Assert.False(verifier.CanVerify(null));
            Assert.False(verifier.Verify(null, Proof(Secret)));
        }

        /// <summary>
        /// A directory source checks the password itself; an identity provider the browser is
        /// sent to has no password here, so its accounts are not served.
        /// </summary>
        [Fact]
        public void External_AsksTheSource()
        {
            CoreHubFixture.Initialize(nameof(UnitTestAccountPasswordElevationVerifier) + nameof(External_AsksTheSource));

            CoreHub.AuthenticationSourceManager.Register(new ExternalSource("test-idp", acceptsPassword: false));
            CoreHub.AuthenticationSourceManager.Register(new ExternalSource("test-ldap", acceptsPassword: true));

            try
            {
                var idp = Add("carol", source: "test-idp");
                var ldap = Add("dave", password: null, source: "test-ldap");
                var orphan = Add("erin", source: "gone-plugin");
                var verifier = new AccountPasswordElevationVerifier();

                Assert.False(verifier.CanVerify(Context(idp)));
                Assert.False(verifier.Verify(Context(idp), Proof(Secret)));

                Assert.True(verifier.CanVerify(Context(ldap)));
                Assert.True(verifier.Verify(Context(ldap), Proof("directory-password")));
                Assert.False(verifier.Verify(Context(ldap), Proof(Secret)));

                Assert.False(verifier.CanVerify(Context(orphan)));
                Assert.False(verifier.Verify(Context(orphan), Proof(Secret)));
            }
            finally
            {
                CoreHub.AuthenticationSourceManager.Unregister("test-idp");
                CoreHub.AuthenticationSourceManager.Unregister("test-ldap");
            }
        }
    }
}
