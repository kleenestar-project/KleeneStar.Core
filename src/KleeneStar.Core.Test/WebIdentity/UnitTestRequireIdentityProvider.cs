using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebInclude;
using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.Extensions.Configuration;
using System.Text;
using WebExpress.WebCore.WebElevation;
using WebExpress.WebCore.WebIdentity;
using Identity = KleeneStar.Model.Entities.Identity;

namespace KleeneStar.Core.Test.WebIdentity
{
    /// <summary>
    /// Provides unit tests for <see cref="AuthenticationSettings.RequireIdentityProvider"/>: the
    /// accounts sign in at an identity provider only, and the administrator account keeps its
    /// password as the emergency access.
    /// </summary>
    [Collection("NonParallelTests")]
    public sealed class UnitTestRequireIdentityProvider : IDisposable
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
            public bool Provisions => true;
            public bool VerifyPassword(Identity account, string password) => password == Secret;
        }

        /// <summary>
        /// Puts the setting back, which is shared by every test of the process.
        /// </summary>
        public void Dispose()
        {
            CoreHub.AuthenticationSettings.RequireIdentityProvider = false;
        }

        /// <summary>
        /// Prepares the database, a directory and an identity provider.
        /// </summary>
        /// <param name="connectionString">The name of the database.</param>
        /// <param name="required">Whether the accounts sign in at an identity provider only.</param>
        private static void Initialize(string connectionString, bool required)
        {
            CoreHubFixture.Initialize(connectionString);

            CoreHub.AuthenticationSourceManager.Register(new ExternalSource("directory", acceptsPassword: true));
            CoreHub.AuthenticationSourceManager.Register(new ExternalSource("keycloak", acceptsPassword: false));
            CoreHub.AuthenticationSettings.RequireIdentityProvider = required;
        }

        /// <summary>
        /// Adds an account.
        /// </summary>
        /// <param name="userName">The user name.</param>
        /// <param name="source">The source, or <see langword="null"/> for an internal account.</param>
        /// <param name="id">The id, or <see langword="null"/> for a new one.</param>
        /// <returns>The stored account.</returns>
        private static Identity Add(string userName, string source = null, Guid? id = null)
        {
            var identity = new Identity(id ?? Guid.NewGuid())
            {
                Name = userName,
                UserName = userName,
                Email = $"{userName}@kleenestar.test",
                State = IdentityState.Active,
                AuthenticationSource = source
            };

            CoreHub.IdentityManager.Add(identity);

            if (source is null)
            {
                ModelHub.SetPasswordHash(identity.Id, IdentityPassword.Hash(identity, Secret), DateTime.UtcNow);
            }

            return CoreHub.IdentityManager.GetIdentity(identity.Id);
        }

        /// <summary>
        /// Asks whether a credential of an account may act.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <param name="personal">Whether it is a personal access token rather than a sign-in.</param>
        /// <returns><see langword="true"/> when it may.</returns>
        private static bool Accepts(Identity account, bool personal = false)
        {
            var issued = DateTimeOffset.UtcNow.AddMinutes(-1);

            return CoreHub.SessionManager.Accepts(SessionCredential.From(new IdentityValidationContext
            {
                Identity = account,
                Grant = personal ? null : "grant-" + account.Id,
                TokenUse = personal ? "pat" : "access",
                TokenId = "jti-" + account.Id,
                IssuedAt = issued,
                ExpiresAt = issued.AddHours(1),
                GrantExpiresAt = personal ? null : issued.AddDays(7)
            }), null);
        }

        /// <summary>
        /// Without the setting every account signs in the way it did.
        /// </summary>
        [Fact]
        public void IsOffByDefault()
        {
            Assert.False(new AuthenticationSettings().RequireIdentityProvider);
            Assert.False(AuthenticationSettings.From(null).RequireIdentityProvider);

            Initialize(nameof(IsOffByDefault), required: false);

            var max = Add("max");
            var ldap = Add("ldap", "directory");

            Assert.Equal(max.Id, CoreHub.CredentialManager.Authenticate("max", Secret)?.Id);
            Assert.Equal(ldap.Id, CoreHub.CredentialManager.Authenticate("ldap", Secret)?.Id);
            Assert.True(CoreHub.AuthenticationSourceManager.ManagesPassword(max));
            Assert.False(CoreHub.AuthenticationSourceManager.IsPasswordClosed(max));
            Assert.True(Accepts(max));
        }

        /// <summary>
        /// The setting is read from the section the identity providers are configured in.
        /// </summary>
        [Fact]
        public void IsReadFromTheAuthenticationSection()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string>
                {
                    ["Authentication:RequireIdentityProvider"] = "true",
                    ["Authentication:OpenIdConnect:0:Key"] = "keycloak"
                })
                .Build();

            Assert.True(AuthenticationSettings.From(configuration).RequireIdentityProvider);
        }

        /// <summary>
        /// A right password signs nobody in but the administrator, whether it is kept here or
        /// checked by a directory, and whether the user name or the address is given.
        /// </summary>
        [Fact]
        public void OnlyTheAdministratorSignsInWithAPassword()
        {
            Initialize(nameof(OnlyTheAdministratorSignsInWithAPassword), required: true);

            var admin = Add("admin", id: KleeneStarDbSeeder.AdministratorId);
            Add("max");
            Add("ldap", "directory");

            Assert.Null(CoreHub.CredentialManager.Authenticate("max", Secret));
            Assert.Null(CoreHub.CredentialManager.Authenticate("max@kleenestar.test", Secret));
            Assert.Null(CoreHub.CredentialManager.Authenticate("ldap", Secret));
            Assert.Equal(admin.Id, CoreHub.CredentialManager.Authenticate("admin", Secret)?.Id);
            Assert.Null(CoreHub.CredentialManager.Authenticate("admin", "wrong"));
        }

        /// <summary>
        /// The emergency access belongs to the account, not to its name: another account that is
        /// called admin has none, and the administrator keeps it under another name.
        /// </summary>
        [Fact]
        public void TheEmergencyAccessIsNoMatterOfTheName()
        {
            Initialize(nameof(TheEmergencyAccessIsNoMatterOfTheName), required: true);

            var administrator = Add("root", id: KleeneStarDbSeeder.AdministratorId);
            Add("admin");

            Assert.Null(CoreHub.CredentialManager.Authenticate("admin", Secret));
            Assert.Equal(administrator.Id, CoreHub.CredentialManager.Authenticate("root", Secret)?.Id);
        }

        /// <summary>
        /// An account of the identity provider signs in as before.
        /// </summary>
        [Fact]
        public void TheIdentityProviderSignsIn()
        {
            Initialize(nameof(TheIdentityProviderSignsIn), required: true);

            var account = CoreHub.CredentialManager.SignInExternal("keycloak", new ExternalAccountClaims("subject-1", "eva", "Eva", "eva@kleenestar.test", true));

            Assert.NotNull(account);
            Assert.False(CoreHub.AuthenticationSourceManager.IsPasswordClosed(account));
            Assert.True(Accepts(account));
        }

        /// <summary>
        /// A session that began with a password ends, the one of the administrator does not.
        /// </summary>
        [Fact]
        public void EndsTheSessionsThatBeganWithAPassword()
        {
            Initialize(nameof(EndsTheSessionsThatBeganWithAPassword), required: false);

            var admin = Add("admin", id: KleeneStarDbSeeder.AdministratorId);
            var max = Add("max");
            var ldap = Add("ldap", "directory");

            Assert.All([admin, max, ldap], x => Assert.True(Accepts(x)));

            CoreHub.AuthenticationSettings.RequireIdentityProvider = true;

            Assert.True(Accepts(admin));
            Assert.False(Accepts(max));
            Assert.False(Accepts(ldap));
        }

        /// <summary>
        /// A personal access token is no sign-in: a script keeps working until its token is
        /// revoked.
        /// </summary>
        [Fact]
        public void KeepsPersonalAccessTokens()
        {
            Initialize(nameof(KeepsPersonalAccessTokens), required: true);

            var max = Add("max");

            ModelHub.Add(new AccessToken { OwnerId = max.Id, Name = "ci", Prefix = "eyJ", TokenId = "jti-" + max.Id, Scopes = "read:tickets", Expires = DateTime.UtcNow.AddDays(30) });

            Assert.True(Accepts(max, personal: true));
        }

        /// <summary>
        /// No link sets a password that is not accepted, and one issued before sets none either.
        /// The administrator still gets one, or the emergency access could not be restored.
        /// </summary>
        [Fact]
        public void OnlyTheAdministratorGetsAPasswordLink()
        {
            Initialize(nameof(OnlyTheAdministratorGetsAPasswordLink), required: false);

            var admin = Add("admin", id: KleeneStarDbSeeder.AdministratorId);
            var max = Add("max");

            Assert.True(CoreHub.CredentialManager.IssuePasswordReset(max.Id, admin.Id, out var earlier).Succeeded);
            Assert.NotNull(CoreHub.CredentialManager.GetPasswordReset(earlier));

            CoreHub.AuthenticationSettings.RequireIdentityProvider = true;

            Assert.Null(CoreHub.CredentialManager.GetPasswordReset(earlier));
            Assert.Equal(CredentialOutcome.ExternalAccount, CoreHub.CredentialManager.IssuePasswordReset(max.Id, admin.Id, out _).Outcome);
            Assert.True(CoreHub.CredentialManager.IssuePasswordReset(admin.Id, admin.Id, out _).Succeeded);
            Assert.True(CoreHub.CredentialManager.IssueRecovery(admin.Id, out _).Succeeded);
        }

        /// <summary>
        /// The administrator confirms privileged actions with the password, nobody else does.
        /// </summary>
        [Fact]
        public void OnlyTheAdministratorConfirmsWithAPassword()
        {
            Initialize(nameof(OnlyTheAdministratorConfirmsWithAPassword), required: true);

            var verifier = new AccountPasswordElevationVerifier();
            var proof = new Dictionary<string, string> { [PasswordElevationVerifier.PasswordField] = Secret };
            var admin = new ElevationVerificationContext { Identity = Add("admin", id: KleeneStarDbSeeder.AdministratorId) };
            var max = new ElevationVerificationContext { Identity = Add("max") };

            Assert.True(verifier.CanVerify(admin));
            Assert.True(verifier.Verify(admin, proof));
            Assert.False(verifier.CanVerify(max));
            Assert.False(verifier.Verify(max, proof));
        }

        /// <summary>
        /// Page and script agree on the name of the tag the identity providers travel in, and the
        /// texts of the script exist in both languages.
        /// </summary>
        [Fact]
        public void ScriptReadsWhatThePageWrites()
        {
            var script = Read("kleenestar.core.signin.js");

            Assert.Contains($"META_NAME = \"{IdentityProviderSignIn.MetaName}\"", script);

            foreach (var key in new[] { "signin.emergency.title", "signin.emergency.hint" })
            {
                Assert.Contains($"\"kleenestar.core:{key}\"", script);
                Assert.Contains($"\"{key}\":", Read("i18n\\en.js"));
                Assert.Contains($"\"{key}\":", Read("i18n\\de.js"));
            }
        }

        /// <summary>
        /// Reads an embedded script of the core.
        /// </summary>
        /// <param name="file">The end of its name.</param>
        /// <returns>The script.</returns>
        private static string Read(string file)
        {
            var assembly = typeof(IncludeSignInScript).Assembly;
            var name = Assert.Single(assembly.GetManifestResourceNames(), x => x.EndsWith("js\\" + file, StringComparison.OrdinalIgnoreCase));

            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!, Encoding.UTF8);

            return reader.ReadToEnd();
        }
    }
}
