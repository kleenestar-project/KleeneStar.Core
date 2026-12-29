using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using KleeneStar.Model.Settings;
using System.Text.Json;
using WebExpress.WebCore.WebElevation;
using WebExpress.WebCore.WebMessage;
using static KleeneStar.Core.Test.SecondFactorFixture;
using Identity = KleeneStar.Model.Entities.Identity;

namespace KleeneStar.Core.Test.WWW.Api
{
    /// <summary>
    /// Tests the sign-in with a second factor at the endpoint every login form posts to: no
    /// credentials are issued without a valid code, and every way back in after a lost device.
    /// </summary>
    [Collection("NonParallelTests")]
    public class UnitTestSecondFactorSignIn
    {
        /// <summary>
        /// Reads the step an answer asks for.
        /// </summary>
        private static string Step(JsonElement body)
        {
            return body.TryGetProperty("secondFactor", out var factor) ? factor.GetProperty("step").GetString() : null;
        }

        /// <summary>
        /// Without a second factor and without the demand for one, the password suffices.
        /// </summary>
        [Fact]
        public void WithoutSecondFactorThePasswordSuffices()
        {
            using var fixture = new SecondFactorFixture(nameof(WithoutSecondFactorThePasswordSuffices));
            var alice = Add("alice");

            var (status, body) = SignIn(alice);

            Assert.Equal(200, status);
            Assert.True(body.GetProperty("success").GetBoolean());
            Assert.Equal([alice.Id], fixture.Issued);
            Assert.Equal([AuditAction.SignedIn], Audited(alice));
        }

        /// <summary>
        /// The sign-in fails without a valid code: with none, a wrong one, one of another
        /// account, an outdated one and one that was used. Nothing is issued until a valid one.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void FailsWithoutAValidCode(bool sqlite)
        {
            using var fixture = new SecondFactorFixture(nameof(FailsWithoutAValidCode), sqlite);
            var alice = Add("alice");
            var bob = Add("bob");
            var (app, _) = fixture.Protect(alice);
            var (bobs, _) = fixture.Protect(bob);
            var otherCode = bobs.Code() == app.Code() ? app.WrongCode() : bobs.Code();

            foreach (var code in new[] { null, "", "  ", app.WrongCode(), otherCode, app.Code(-4), "abcdef", app.Code() + "0" })
            {
                var (status, body) = SignIn(alice, code);

                Assert.Equal(401, status);
                Assert.False(body.GetProperty("success").GetBoolean());
                Assert.Equal("code", Step(body));
                Assert.False(body.GetProperty("secondFactor").TryGetProperty("secret", out _));
            }

            Assert.Empty(fixture.Issued);
            Assert.DoesNotContain(AuditAction.SignedIn, Audited(alice));
            Assert.Contains(AuditAction.SecondFactorRequested, Audited(alice));
            Assert.Contains(AuditAction.SignInFailed, Audited(alice));

            var valid = app.Code();

            Assert.Equal(200, SignIn(alice, valid[..3] + " " + valid[3..]).Status);
            Assert.Equal([alice.Id], fixture.Issued);
            Assert.Equal(AuditAction.SignedIn, Audited(alice).Last());

            // the code somebody watched being typed is worth nothing, nor is the one before it
            Assert.Equal(401, SignIn(alice, valid).Status);
            Assert.Equal(401, SignIn(alice, app.Code(-1)).Status);
            Assert.Single(fixture.Issued);

            fixture.Clock.Advance(TimeSpan.FromSeconds(30));
            Assert.Equal(200, SignIn(alice, app.Code()).Status);
        }

        /// <summary>
        /// A wrong password is refused without a word about the second factor, whatever the code.
        /// </summary>
        [Fact]
        public void WrongPasswordTellsNothing()
        {
            using var fixture = new SecondFactorFixture(nameof(WrongPasswordTellsNothing));
            var alice = Add("alice");
            var (app, _) = fixture.Protect(alice);

            var (status, body) = SignIn(alice, app.Code(), "wrong password");

            Assert.Equal(401, status);
            Assert.Null(Step(body));
            Assert.Empty(fixture.Issued);

            // the code was not looked at, so it still works
            Assert.Equal(200, SignIn(alice, app.Code()).Status);
        }

        /// <summary>
        /// Five wrong codes lock the check, for a valid code too, and each further round locks
        /// twice as long; an accepted code ends the count.
        /// </summary>
        [Fact]
        public void WrongCodesLockTheCheck()
        {
            using var fixture = new SecondFactorFixture(nameof(WrongCodesLockTheCheck));
            var alice = Add("alice");
            var (app, recovery) = fixture.Protect(alice);
            var manager = CoreHub.SecondFactorManager;

            foreach (var minutes in new[] { 15, 30, 60 })
            {
                for (var i = 0; i < ISecondFactorManager.AttemptsPerLock; i++)
                {
                    Assert.Equal(SecondFactorOutcome.WrongCode, manager.Verify(alice.Id, app.WrongCode()).Outcome);
                }

                Assert.Equal(SecondFactorOutcome.Locked, manager.Verify(alice.Id, app.Code()).Outcome);
                Assert.Equal(SecondFactorOutcome.Locked, manager.Verify(alice.Id, recovery[0]).Outcome);
                Assert.Equal(401, SignIn(alice, app.Code()).Status);

                fixture.Clock.Advance(TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(1));
                Assert.Equal(SecondFactorOutcome.Locked, manager.Verify(alice.Id, app.Code()).Outcome);
                fixture.Clock.Advance(TimeSpan.FromSeconds(2));
            }

            Assert.Empty(fixture.Issued);
            Assert.Equal(200, SignIn(alice, app.Code()).Status);

            // the count starts again
            for (var i = 0; i < ISecondFactorManager.AttemptsPerLock - 1; i++)
            {
                manager.Verify(alice.Id, app.WrongCode());
            }

            fixture.Clock.Advance(TimeSpan.FromSeconds(30));
            Assert.True(manager.Verify(alice.Id, app.Code()).Succeeded);
        }

        /// <summary>
        /// One code signs in once, however many requests carry it at the same moment, and
        /// attempts sent together do not share one count.
        /// </summary>
        [Fact]
        public async Task ConcurrentAttemptsAreCountedOneByOne()
        {
            using var fixture = new SecondFactorFixture(nameof(ConcurrentAttemptsAreCountedOneByOne), sqlite: true);
            var alice = Add("alice");
            var (app, recovery) = fixture.Protect(alice);

            async Task<SecondFactorOutcome[]> Together(int count, string code)
            {
                return await Task.WhenAll(Enumerable.Range(0, count).Select(_ => Task.Run(() => CoreHub.SecondFactorManager.Verify(alice.Id, code).Outcome)));
            }

            Assert.Single(await Together(4, app.Code()), x => x == SecondFactorOutcome.Succeeded);

            fixture.Clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Single(await Together(4, recovery[0]), x => x == SecondFactorOutcome.Succeeded);

            fixture.Clock.Advance(TimeSpan.FromMinutes(20));
            Assert.True(CoreHub.SecondFactorManager.Verify(alice.Id, app.Code()).Succeeded);

            var wrong = await Together(8, app.WrongCode());

            Assert.Equal(ISecondFactorManager.AttemptsPerLock, wrong.Count(x => x == SecondFactorOutcome.WrongCode));
            Assert.Equal(3, wrong.Count(x => x == SecondFactorOutcome.Locked));
        }

        /// <summary>
        /// Where the installation demands a second factor, an account without one sets it up
        /// during the sign-in and has no session before that. The secret is answered once per
        /// setup, and the recovery codes once.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DemandedSecondFactorIsSetUpDuringTheSignIn(bool sqlite)
        {
            using var fixture = new SecondFactorFixture(nameof(DemandedSecondFactorIsSetUpDuringTheSignIn), sqlite);
            var alice = Add("alice");

            Assert.True(CoreHub.SecondFactorManager.SetRequired(true, Guid.Empty).Succeeded);

            // a code without a setup begins one
            var (status, first) = SignIn(alice, "123456");
            Assert.Equal(401, status);
            Assert.Equal("setup", Step(first));

            // a request without a code begins it anew
            var (_, begun) = SignIn(alice);
            var factor = begun.GetProperty("secondFactor");
            var setup = factor.GetProperty("setup").GetString();
            var app = new App(factor.GetProperty("secret").GetString(), fixture.Clock);

            Assert.NotEqual(first.GetProperty("secondFactor").GetProperty("secret").GetString(), factor.GetProperty("secret").GetString());
            Assert.StartsWith("otpauth://totp/KleeneStar:alice?secret=", factor.GetProperty("uri").GetString());

            var (refused, wrong) = SignIn(alice, app.WrongCode(), setup: setup);
            Assert.Equal(401, refused);
            Assert.Equal("setup", Step(wrong));
            Assert.False(wrong.GetProperty("secondFactor").TryGetProperty("secret", out _));
            Assert.Empty(fixture.Issued);
            Assert.False(CoreHub.SecondFactorManager.IsActive(alice.Id));

            var (accepted, done) = SignIn(alice, app.Code(), setup: setup);
            Assert.Equal(200, accepted);
            Assert.Equal(ISecondFactorManager.RecoveryCodeCount, done.GetProperty("recoveryCodes").GetArrayLength());
            Assert.Equal([alice.Id], fixture.Issued);

            // from now on the code is asked for, and the one of the setup is spent
            Assert.Equal("code", Step(SignIn(alice).Body));
            Assert.Equal(401, SignIn(alice, app.Code()).Status);

            fixture.Clock.Advance(TimeSpan.FromSeconds(30));
            var (again, plain) = SignIn(alice, app.Code());
            Assert.Equal(200, again);
            Assert.False(plain.TryGetProperty("recoveryCodes", out _));
        }

        /// <summary>
        /// Two sign-ins set up at the same time: the code of the replaced QR code is no guess,
        /// but is told apart and answered with a QR code that works. Once one window completed
        /// the setup, the other is asked for the code of the app.
        /// </summary>
        [Fact]
        public void ReplacedSetupStartsAnewDuringTheSignIn()
        {
            using var fixture = new SecondFactorFixture(nameof(ReplacedSetupStartsAnewDuringTheSignIn));
            var alice = Add("alice");
            CoreHub.SecondFactorManager.SetRequired(true, Guid.Empty);

            (App App, string Setup) Shown(JsonElement body)
            {
                var factor = body.GetProperty("secondFactor");

                return (new App(factor.GetProperty("secret").GetString(), fixture.Clock), factor.GetProperty("setup").GetString());
            }

            var first = Shown(SignIn(alice).Body);
            var second = Shown(SignIn(alice).Body);
            Assert.NotEqual(first.Setup, second.Setup);

            // more often than wrong codes are allowed, and still not locked
            for (var i = 0; i < ISecondFactorManager.AttemptsPerLock + 1; i++)
            {
                var (status, body) = SignIn(alice, first.App.Code(), setup: first.Setup);

                Assert.Equal(401, status);
                Assert.Equal("setup", Step(body));
                Assert.Equal("kleenestar.core:secondfactor.signin.superseded", body.GetProperty("message").GetString());
                second = Shown(body);
            }

            Assert.Equal(200, SignIn(alice, second.App.Code(), setup: second.Setup).Status);

            for (var i = 0; i < ISecondFactorManager.AttemptsPerLock + 1; i++)
            {
                var (status, body) = SignIn(alice, first.App.Code(), setup: first.Setup);

                Assert.Equal(401, status);
                Assert.Equal("code", Step(body));
                Assert.Equal("kleenestar.core:secondfactor.signin.completed", body.GetProperty("message").GetString());
            }

            Assert.Single(fixture.Issued);
            fixture.Clock.Advance(TimeSpan.FromMinutes(1));
            Assert.Equal(200, SignIn(alice, second.App.Code()).Status);
        }

        /// <summary>
        /// The same in the profile: the window whose setup was replaced or completed elsewhere
        /// is told to begin again (409), and its codes cost no attempt.
        /// </summary>
        [Fact]
        public void ReplacedSetupIsToldInTheProfile()
        {
            using var fixture = new SecondFactorFixture(nameof(ReplacedSetupIsToldInTheProfile)) { Confirmed = true };
            var alice = Add("alice");
            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.Profile.SecondFactor();
            fixture.Caller = alice;

            (App App, string Setup) Begin()
            {
                var body = Read(endpoint.Begin(Post(new { }))).Body;

                return (new App(body.GetProperty("secret").GetString(), fixture.Clock), body.GetProperty("setup").GetString());
            }

            (int Status, JsonElement Body) Confirm((App App, string Setup) shown) =>
                Read(endpoint.Confirm(Post(new { setup = shown.Setup, code = shown.App.Code() }, "PUT")));

            var first = Begin();
            var second = Begin();

            for (var i = 0; i < ISecondFactorManager.AttemptsPerLock + 1; i++)
            {
                var (status, body) = Confirm(first);

                Assert.Equal(409, status);
                Assert.Equal("kleenestar.core:secondfactor.superseded", body.GetProperty("message").GetString());
            }

            Assert.False(CoreHub.SecondFactorManager.IsActive(alice.Id));
            Assert.Equal(200, Confirm(second).Status);
            Assert.Equal(409, Confirm(first).Status);
            Assert.Equal(409, Confirm(second).Status);
            Assert.True(CoreHub.SecondFactorManager.IsActive(alice.Id));
        }

        /// <summary>
        /// The initial password, which the console of the first start shows, leaves nothing
        /// behind that outlives it: no token is created under it, and its change ends every
        /// other session. An ordinary change ends none.
        /// </summary>
        [Fact]
        public void InitialPasswordLeavesNothingBehind()
        {
            using var fixture = new SecondFactorFixture(nameof(InitialPasswordLeavesNothingBehind));
            var alice = Add("alice");
            var tokens = new global::KleeneStar.Core.WWW.Api._1_.Profile.Tokens.Index();
            var password = new global::KleeneStar.Core.WWW.Api._1_.Profile.Password();
            fixture.Caller = alice;

            IResponse Change(string from, string to) => password.Update(Post(new { currentPassword = from, newPassword = to, confirmPassword = to }, "PUT", grant: "mine"));
            string[] Others() => [.. CoreHub.IdentitySessionManager.GetSessions(alice.Id).Select(x => x.GrantId).Where(x => x != "mine")];

            ModelHub.SetPasswordHash(alice.Id, IdentityPassword.Hash(alice, Password), DateTime.UtcNow, changeRequired: true);
            AddSession(alice);

            var refused = tokens.Create(Post(new { name = "CI" }));
            Assert.Equal(400, refused.Status);
            Assert.Contains("profile.tokens.passwordrequired", Assert.IsType<string>(refused.Content));
            Assert.Empty(CoreHub.AccessTokenManager.GetAccessTokens(alice.Id));

            // the initial password again is no change
            Assert.NotEqual(200, Change(Password, Password).Status);
            Assert.Equal(["g-alice"], Others());

            Assert.Equal(200, Change(Password, "a passphrase of my own").Status);
            Assert.False(CoreHub.IdentityManager.GetIdentity(alice.Id).PasswordChangeRequired);
            Assert.Empty(Others());

            AddSession(alice);
            Assert.Equal(200, Change("a passphrase of my own", "another passphrase").Status);
            Assert.Equal(["g-alice"], Others());

            // a reset link that replaces such a password ends them too
            ModelHub.SetPasswordHash(alice.Id, IdentityPassword.Hash(alice, Password), DateTime.UtcNow, changeRequired: true);
            Assert.True(CoreHub.CredentialManager.IssuePasswordReset(alice.Id, Guid.Empty, out var secret).Succeeded);
            AddSession(alice);
            Assert.True(CoreHub.CredentialManager.CompletePasswordReset(secret, "a third passphrase").Succeeded);
            Assert.Empty(Others());
        }

        /// <summary>
        /// An account of an external source is never asked, even where a second factor is
        /// demanded: its sign-in is the source's.
        /// </summary>
        [Fact]
        public void ExternalAccountsAreNotAsked()
        {
            using var fixture = new SecondFactorFixture(nameof(ExternalAccountsAreNotAsked));
            var external = Add("carol", "directory");

            CoreHub.SecondFactorManager.SetRequired(true, Guid.Empty);

            Assert.Equal(SecondFactorDemand.None, CoreHub.SecondFactorManager.GetDemand(external));
            Assert.Null(CoreHub.SecondFactorManager.Begin(external.Id));
            Assert.False(CoreHub.SecondFactorManager.LacksRequired(external.Id));
            Assert.Equal(SecondFactorOutcome.NotApplicable, CoreHub.SecondFactorManager.Verify(external.Id, "123456").Outcome);
        }

        /// <summary>
        /// Recovery, first way: a recovery code signs in once. The others keep working, renewed
        /// ones replace them all, and nobody else's work.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RecoveryCodeSignsInOnce(bool sqlite)
        {
            using var fixture = new SecondFactorFixture(nameof(RecoveryCodeSignsInOnce), sqlite);
            var alice = Add("alice");
            var bob = Add("bob");
            var (_, codes) = fixture.Protect(alice);
            var (_, bobs) = fixture.Protect(bob);

            Assert.Equal(ISecondFactorManager.RecoveryCodeCount, codes.Distinct().Count());
            Assert.All(codes, x => Assert.Matches(@"^\d{4}-\d{4}-\d{4}-\d{4}$", x));

            Assert.Equal(200, SignIn(alice, codes[0]).Status);
            Assert.Equal([alice.Id], fixture.Issued);
            Assert.Equal(9, CoreHub.SecondFactorManager.GetState(alice.Id).RecoveryCodesLeft);

            Assert.Equal(401, SignIn(alice, codes[0]).Status);
            Assert.Equal(401, SignIn(alice, bobs[0]).Status);

            // however it is typed
            Assert.Equal(200, SignIn(alice, codes[1].Replace("-", "")).Status);
            Assert.Equal(200, SignIn(alice, " " + codes[2].Replace("-", " ")).Status);

            var renewed = CoreHub.SecondFactorManager.RenewRecoveryCodes(alice.Id).RecoveryCodes;

            Assert.Equal(401, SignIn(alice, codes[3]).Status);
            Assert.Equal(200, SignIn(alice, renewed[0]).Status);
            Assert.Equal(9, CoreHub.SecondFactorManager.GetState(alice.Id).RecoveryCodesLeft);
        }

        /// <summary>
        /// Recovery, second way: an administrator resets the second factor. The endpoint demands
        /// a confirmation, refuses everybody else, and the account signs in with its password
        /// again - or, where a second factor is demanded, sets a new one up.
        /// </summary>
        [Fact]
        public void AdministratorResetsTheSecondFactor()
        {
            using var fixture = new SecondFactorFixture(nameof(AdministratorResetsTheSecondFactor));
            var alice = Add("alice");
            var bob = Add("bob");
            var admin = AddAdministrator("root");
            var (_, codes) = fixture.Protect(alice);
            var (own, _) = fixture.Protect(admin);
            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.Identities.SecondFactors();

            (int Status, JsonElement Body) Reset(Identity target, string bearer = null) => Read(endpoint.Reset(Post(new { identityId = target.Id }, bearer: bearer)));

            Assert.Equal(403, Reset(alice).Status);
            fixture.Caller = bob;
            Assert.Equal(403, Reset(alice).Status);

            fixture.Caller = admin;
            var token = AddToken(admin);
            Assert.Equal(admin.Id, CoreHub.SessionManager.GetCurrentIdentityId(Post(new { }, bearer: token)));
            Assert.Equal(403, Reset(alice, token).Status);
            Assert.Equal(400, Reset(bob).Status);
            Assert.Equal(400, Reset(admin).Status);
            Assert.Empty(fixture.Demanded);

            Assert.Throws<ConfirmationMissingException>(() => Reset(alice));
            Assert.Equal([(typeof(ResetSecondFactorAction), "alice")], fixture.Demanded);
            Assert.True(CoreHub.SecondFactorManager.IsActive(alice.Id));

            AddSession(alice);
            AddSession(bob);

            fixture.Confirmed = true;
            Assert.Equal(200, Reset(alice).Status);
            Assert.False(CoreHub.SecondFactorManager.IsActive(alice.Id));
            Assert.Empty(CoreHub.IdentitySessionManager.GetSessions(alice.Id));
            Assert.Single(CoreHub.IdentitySessionManager.GetSessions(bob.Id));

            // the password alone signs in, and the recovery codes went with the second factor
            Assert.Equal(200, SignIn(alice).Status);

            Assert.True(CoreHub.SecondFactorManager.SetRequired(true, admin.Id).Succeeded);
            Assert.Equal("setup", Step(SignIn(alice).Body));
            Assert.Equal("setup", Step(SignIn(alice, codes[0]).Body));
            Assert.Equal(200, SignIn(admin, own.Code()).Status);
        }

        /// <summary>
        /// Recovery, third way: the emergency link of the administrator account. Starting with
        /// the setting leaves the second factor in force; using the link removes it together
        /// with the old password, and an ordinary reset link never does.
        /// </summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void RecoveryLinkRemovesTheSecondFactorWhenUsed(bool sqlite)
        {
            using var fixture = new SecondFactorFixture(nameof(RecoveryLinkRemovesTheSecondFactorWhenUsed), sqlite);

            using (var db = ModelHub.CreateDbContext())
            {
                KleeneStarDbSeeder.RestoreAdministrator(db);
            }

            var admin = CoreHub.IdentityManager.GetIdentity(KleeneStarDbSeeder.AdministratorId);
            ModelHub.SetPasswordHash(admin.Id, IdentityPassword.Hash(admin, Password), DateTime.UtcNow);
            admin = CoreHub.IdentityManager.GetIdentity(admin.Id);
            fixture.Protect(admin);

            // an ordinary link sets the password and nothing else
            Assert.True(CoreHub.CredentialManager.IssuePasswordReset(admin.Id, Guid.Empty, out var ordinary).Succeeded);
            Assert.True(CoreHub.CredentialManager.CompletePasswordReset(ordinary, "a passphrase of my own").Succeeded);
            Assert.Equal("code", Step(SignIn(admin, null, "a passphrase of my own").Body));

            var secret = AdministratorRecovery.Run(new AdministratorSettings { RecoverAccess = true }, null, TimeSpan.Zero);

            Assert.NotNull(secret);
            Assert.Equal("code", Step(SignIn(admin, null, "a passphrase of my own").Body));
            Assert.Empty(fixture.Issued);

            Assert.True(CoreHub.CredentialManager.CompletePasswordReset(secret, "another passphrase").Succeeded);
            Assert.False(CoreHub.SecondFactorManager.IsActive(admin.Id));
            Assert.Equal(200, SignIn(admin, null, "another passphrase").Status);
            Assert.Equal([admin.Id], fixture.Issued);

            // the link is spent, so it removes no second factor set up afterwards
            fixture.Protect(admin);
            Assert.Equal(CredentialOutcome.InvalidLink, CoreHub.CredentialManager.CompletePasswordReset(secret, "a third passphrase").Outcome);
            Assert.True(CoreHub.SecondFactorManager.IsActive(admin.Id));
        }

        /// <summary>
        /// An installation whose key was replaced accepts no code - it opens for nobody - and
        /// the recovery codes still work.
        /// </summary>
        [Fact]
        public void ReplacedKeyLeavesTheRecoveryCodes()
        {
            using var fixture = new SecondFactorFixture(nameof(ReplacedKeyLeavesTheRecoveryCodes));
            var alice = Add("alice");
            var (app, codes) = fixture.Protect(alice);

            UseKey([.. Enumerable.Repeat((byte)7, 32)]);

            Assert.Equal(401, SignIn(alice, app.Code()).Status);
            Assert.Equal(200, SignIn(alice, codes[0]).Status);

            // without any key a setup is refused as a sign-in that could not be completed
            UseKey(null);
            CoreHub.SecondFactorManager.SetRequired(true, Guid.Empty);
            var (status, body) = SignIn(Add("bob"));

            Assert.Equal(401, status);
            Assert.Null(Step(body));
            Assert.Single(fixture.Issued);
        }

        /// <summary>
        /// Every token of an account with a second factor demands a code of its own. A form with
        /// a mistake demands none, and an account without a second factor is not asked.
        /// </summary>
        [Fact]
        public void TokenDemandsTheSecondFactor()
        {
            using var fixture = new SecondFactorFixture(nameof(TokenDemandsTheSecondFactor));
            var alice = Add("alice");
            var bob = Add("bob");
            fixture.Protect(alice);
            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.Profile.Tokens.Index();

            fixture.Caller = alice;
            Assert.Equal(400, endpoint.Create(Post(new { name = "" })).Status);
            Assert.Empty(fixture.Demanded);

            Assert.Throws<ConfirmationMissingException>(() => endpoint.Create(Post(new { name = "CI" })));

            // a token cannot create another one either; the framework answers it that there is
            // no confirmation it could give
            var token = AddToken(alice);
            Assert.Equal(alice.Id, CoreHub.SessionManager.GetCurrentIdentityId(Post(new { }, bearer: token)));
            Assert.Throws<ConfirmationMissingException>(() => endpoint.Create(Post(new { name = "CI" }, bearer: token)));

            Assert.Equal(2, fixture.Demanded.Count);
            Assert.All(fixture.Demanded, x => Assert.Equal((typeof(CreateTokenAction), "CI"), x));
            Assert.Equal("Existing", Assert.Single(CoreHub.AccessTokenManager.GetAccessTokens(alice.Id)).Name);

            fixture.Demanded.Clear();
            fixture.Caller = bob;
            endpoint.Create(Post(new { name = "CI" }));
            Assert.Empty(fixture.Demanded);
        }

        /// <summary>
        /// The owner's endpoint: starting, renewing and removing are confirmed first, a personal
        /// access token does none of it, and the setup is confirmed by its code.
        /// </summary>
        [Fact]
        public void OwnerManagesTheSecondFactor()
        {
            using var fixture = new SecondFactorFixture(nameof(OwnerManagesTheSecondFactor));
            var alice = Add("alice");
            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.Profile.SecondFactor();

            Assert.Equal(403, endpoint.Begin(Post(new { })).Status);

            fixture.Caller = alice;
            var token = AddToken(alice);
            Assert.Equal(alice.Id, CoreHub.SessionManager.GetCurrentIdentityId(Post(new { }, bearer: token)));
            Assert.Equal(403, endpoint.Begin(Post(new { }, bearer: token)).Status);
            Assert.Equal(403, endpoint.Confirm(Post(new { code = "123456" }, "PUT", token)).Status);
            Assert.Equal(403, endpoint.Renew(Post(new { }, "PATCH", token)).Status);
            Assert.Equal(403, endpoint.Remove(Post(new { }, "DELETE", token)).Status);
            Assert.Throws<ConfirmationMissingException>(() => endpoint.Begin(Post(new { })));
            Assert.Throws<ConfirmationMissingException>(() => endpoint.Renew(Post(new { }, "PATCH")));
            Assert.Throws<ConfirmationMissingException>(() => endpoint.Remove(Post(new { }, "DELETE")));
            Assert.All(fixture.Demanded, x => Assert.Equal(typeof(ManageSecondFactorAction), x.Action));

            fixture.Confirmed = true;
            var begun = Read(endpoint.Begin(Post(new { }))).Body;
            var app = new App(begun.GetProperty("secret").GetString(), fixture.Clock);
            var setup = begun.GetProperty("setup").GetString();

            Assert.Equal(400, Read(endpoint.Confirm(Post(new { code = app.Code() }, "PUT"))).Status);
            Assert.Equal(400, Read(endpoint.Confirm(Post(new { setup, code = app.WrongCode() }, "PUT"))).Status);
            Assert.False(CoreHub.SecondFactorManager.IsActive(alice.Id));

            var (status, body) = Read(endpoint.Confirm(Post(new { setup, code = app.Code() }, "PUT")));
            Assert.Equal(200, status);
            Assert.Equal(ISecondFactorManager.RecoveryCodeCount, body.GetProperty("recoveryCodes").GetArrayLength());

            // moving to another device: the former one works until the new one is confirmed
            fixture.Clock.Advance(TimeSpan.FromMinutes(1));
            begun = Read(endpoint.Begin(Post(new { }))).Body;
            var next = new App(begun.GetProperty("secret").GetString(), fixture.Clock);
            setup = begun.GetProperty("setup").GetString();
            Assert.Equal(200, SignIn(alice, app.Code()).Status);
            Assert.Equal(200, Read(endpoint.Confirm(Post(new { setup, code = next.Code() }, "PUT"))).Status);
            fixture.Clock.Advance(TimeSpan.FromMinutes(1));
            Assert.Equal(401, SignIn(alice, app.Code() == next.Code() ? next.WrongCode() : app.Code()).Status);
            Assert.Equal(200, SignIn(alice, next.Code()).Status);

            // where it is demanded it stays
            CoreHub.SecondFactorManager.SetRequired(true, alice.Id);
            Assert.Equal(400, Read(endpoint.Remove(Post(new { }, "DELETE"))).Status);
            Assert.True(CoreHub.SecondFactorManager.IsActive(alice.Id));

            CoreHub.SecondFactorManager.SetRequired(false, alice.Id);
            Assert.Equal(200, Read(endpoint.Remove(Post(new { }, "DELETE"))).Status);
            Assert.False(CoreHub.SecondFactorManager.IsActive(alice.Id));
            Assert.Equal(200, SignIn(alice).Status);
        }

        /// <summary>
        /// Guessing the code of a setup is locked like guessing one of a sign-in: whoever holds
        /// a session but never saw the secret must not end up with recovery codes.
        /// </summary>
        [Fact]
        public void SetupIsLockedToo()
        {
            using var fixture = new SecondFactorFixture(nameof(SetupIsLockedToo));
            var alice = Add("alice");
            var setup = CoreHub.SecondFactorManager.Begin(alice.Id);
            var app = new App(setup.Secret, fixture.Clock);

            for (var i = 0; i < ISecondFactorManager.AttemptsPerLock; i++)
            {
                Assert.Equal(SecondFactorOutcome.WrongCode, CoreHub.SecondFactorManager.Confirm(alice.Id, setup.Id, app.WrongCode()).Outcome);
            }

            Assert.Equal(SecondFactorOutcome.Locked, CoreHub.SecondFactorManager.Confirm(alice.Id, setup.Id, app.Code()).Outcome);
            fixture.Clock.Advance(TimeSpan.FromMinutes(16));
            Assert.True(CoreHub.SecondFactorManager.Confirm(alice.Id, setup.Id, app.Code()).Succeeded);
        }

        /// <summary>
        /// An internal administrator demands a second factor only once they have one; switching
        /// the demand on ends the sessions of the internal accounts without one, and one that
        /// was not listed yet ends with its next request.
        /// </summary>
        [Fact]
        public void DemandEndsSessionsWithoutASecondFactor()
        {
            using var fixture = new SecondFactorFixture(nameof(DemandEndsSessionsWithoutASecondFactor));
            var admin = AddAdministrator("root");
            var alice = Add("alice");
            var carol = Add("carol", "directory");

            foreach (var account in new[] { admin, alice, carol })
            {
                AddSession(account);
            }

            Assert.Equal(SecondFactorOutcome.NotSetUp, CoreHub.SecondFactorManager.SetRequired(true, admin.Id).Outcome);
            Assert.False(CoreHub.SecondFactorManager.IsRequired());

            fixture.Protect(admin);
            Assert.True(CoreHub.SecondFactorManager.SetRequired(true, admin.Id).Succeeded);
            Assert.True(CoreHub.SecondFactorManager.IsRequired());

            Assert.Single(CoreHub.IdentitySessionManager.GetSessions(admin.Id));
            Assert.Empty(CoreHub.IdentitySessionManager.GetSessions(alice.Id));
            Assert.Single(CoreHub.IdentitySessionManager.GetSessions(carol.Id));

            SessionCredential Credential(Identity account) => new(account, null, false, null) { GrantId = "late-" + Guid.NewGuid(), Expires = DateTime.UtcNow.AddHours(1) };

            Assert.True(CoreHub.IdentitySessionManager.Accepts(Credential(admin), null));
            Assert.True(CoreHub.IdentitySessionManager.Accepts(Credential(carol), null));
            Assert.False(CoreHub.IdentitySessionManager.Accepts(Credential(alice), null));
        }

        /// <summary>
        /// The policy is changed by administrators who confirmed it: not by others, and not with
        /// a token, which would lift the second factor of everybody once it is stolen.
        /// </summary>
        [Fact]
        public void PolicyIsClosedToTokens()
        {
            using var fixture = new SecondFactorFixture(nameof(PolicyIsClosedToTokens));
            var admin = AddAdministrator("root");
            var alice = Add("alice");
            fixture.Protect(admin);
            CoreHub.SecondFactorManager.SetRequired(true, admin.Id);
            var endpoint = new global::KleeneStar.Core.WWW.Api._1_.SignInPolicy.Index();
            var body = new { SecondFactorRequired = false };

            Assert.Equal(403, endpoint.Update(Post(body, "PUT")).Status);
            fixture.Caller = alice;
            Assert.Equal(403, endpoint.Update(Post(body, "PUT")).Status);
            Assert.Equal(403, endpoint.Retrieve(Post(new { }, "GET")).Status);

            fixture.Caller = admin;
            var token = AddToken(admin);
            Assert.Equal(admin.Id, CoreHub.SessionManager.GetCurrentIdentityId(Post(new { }, bearer: token)));
            Assert.Equal(403, endpoint.Update(Post(body, "PUT", token)).Status);
            Assert.Empty(fixture.Demanded);

            Assert.Throws<ConfirmationMissingException>(() => endpoint.Update(Post(body, "PUT")));
            Assert.Single(fixture.Demanded);
            Assert.True(CoreHub.SecondFactorManager.IsRequired());
        }

        /// <summary>
        /// The confirmation of privileged actions takes a code from accounts that have a second
        /// factor, spends it, and serves nobody else.
        /// </summary>
        [Fact]
        public void ElevationTakesACode()
        {
            using var fixture = new SecondFactorFixture(nameof(ElevationTakesACode));
            var alice = Add("alice");
            var bob = Add("bob");
            var (app, codes) = fixture.Protect(alice);
            var verifier = new TotpElevationVerifier();
            var context = new ElevationVerificationContext { Identity = alice };

            static Dictionary<string, string> Proof(string code) => new() { [TotpElevationVerifier.CodeField] = code };

            Assert.Equal(ElevationAssurance.MultiFactor, verifier.Assurance);
            Assert.True(verifier.CanVerify(context));
            Assert.False(verifier.CanVerify(new ElevationVerificationContext { Identity = bob }));
            Assert.False(verifier.CanVerify(new ElevationVerificationContext()));
            Assert.False(verifier.CanVerify(null));

            Assert.False(verifier.Verify(context, null));
            Assert.False(verifier.Verify(context, new Dictionary<string, string>()));
            Assert.False(verifier.Verify(context, Proof(app.WrongCode())));
            Assert.False(verifier.Verify(new ElevationVerificationContext { Identity = bob }, Proof(app.Code())));

            var code = app.Code();
            Assert.True(verifier.Verify(context, Proof(code)));
            Assert.False(verifier.Verify(context, Proof(code)));
            Assert.Equal(401, SignIn(alice, code).Status);
            Assert.True(verifier.Verify(context, Proof(codes[0])));
        }

        /// <summary>
        /// An account moved to another source takes no second factor along, and a removed account
        /// leaves none behind.
        /// </summary>
        [Fact]
        public void SecondFactorEndsWithTheSourceAndTheAccount()
        {
            using var fixture = new SecondFactorFixture(nameof(SecondFactorEndsWithTheSourceAndTheAccount), sqlite: true);
            var alice = Add("alice");
            var bob = Add("bob");
            fixture.Protect(alice);
            fixture.Protect(bob);

            alice.AuthenticationSource = "directory";
            CoreHub.IdentityManager.Update(alice);
            Assert.DoesNotContain(alice.Id, CoreHub.SecondFactorManager.GetProtectedIdentityIds());

            CoreHub.IdentityManager.Remove(bob.Id);

            using var db = ModelHub.CreateDbContext();
            Assert.Empty(db.SecondFactors);
            Assert.Empty(db.SecondFactorRecoveryCodes);
        }

        /// <summary>
        /// What the database holds gives neither secret nor recovery code away.
        /// </summary>
        [Fact]
        public void DatabaseHoldsNoSecretInTheClear()
        {
            using var fixture = new SecondFactorFixture(nameof(DatabaseHoldsNoSecretInTheClear));
            var alice = Add("alice");
            var (app, codes) = fixture.Protect(alice);

            var stored = ModelHub.GetSecondFactor(alice.Id);
            var text = stored.Secret + string.Concat(stored.RecoveryCodes.Select(x => x.CodeHash));

            Assert.DoesNotContain(TimeBasedCode.ToBase32(app.Secret), text);
            Assert.DoesNotContain(Convert.ToHexString(app.Secret), text);
            Assert.All(codes, x => Assert.DoesNotContain(x.Replace("-", ""), text));
        }

        /// <summary>
        /// Adds a session of an account.
        /// </summary>
        /// <param name="account">The account.</param>
        private static void AddSession(Identity account)
        {
            ModelHub.TouchIdentitySession(new IdentitySession
            {
                OwnerId = account.Id,
                GrantId = "g-" + account.UserName,
                Device = "Test",
                Client = "Test",
                Expires = DateTime.UtcNow.AddDays(1)
            });
        }

        /// <summary>
        /// Adds a member of the administrators group.
        /// </summary>
        /// <param name="userName">The user name.</param>
        /// <returns>The stored account.</returns>
        private static Identity AddAdministrator(string userName)
        {
            var account = Add(userName);

            using (var db = ModelHub.CreateDbContext())
            {
                var group = db.Groups.FirstOrDefault(x => x.Id == Group.AdministratorsId);

                if (group is null)
                {
                    group = new Group { Id = Group.AdministratorsId, Name = "Administrators", State = GroupState.Active };
                    db.Groups.Add(group);
                }

                db.Identities.First(x => x.Id == account.Id).GroupMemberships.Add(new IdentityGroupMembership { Group = group });
                db.SaveChanges();
            }

            return CoreHub.IdentityManager.GetIdentity(account.Id);
        }
    }
}
