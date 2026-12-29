using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebIdentity;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
// the framework carries an identity of its own in the namespace this file imports, so the
// stored one is named explicitly rather than by the name both of them carry
using IdentityEntity = KleeneStar.Model.Entities.Identity;

namespace KleeneStar.Core.WWW.Api._1_
{
    /// <summary>
    /// Represents a session that manages authentication and credential validation for REST API requests.
    /// </summary>
    /// <remarks>
    /// The password is checked by the source the account names
    /// (<see cref="WebManager.ICredentialManager.Authenticate"/>): the stored hash for an
    /// internal account, the directory for an external one that takes passwords. An account of
    /// an identity provider the browser is sent to (OpenID Connect) is refused here - its
    /// password is not this form's to receive.
    /// <para>
    /// The answer is the <em>stored</em> account rather than a fabricated one, which is what
    /// everything per-user reads back off the session
    /// (<see cref="WebManager.ISessionManager.GetCurrentIdentityId"/>): the author of a comment,
    /// the owner of a like, the addressee of a notification, the actor of an audit event.
    /// </para>
    /// <para>
    /// An accepted password is not yet a sign-in where the account has a second factor or the
    /// installation demands one: <see cref="EstablishIdentity"/> issues no credentials before a
    /// code was accepted, whoever posts here - the login forms of the core and the portal, or a
    /// script. The caller sends the same request again with a <c>code</c>; nothing is kept on
    /// the server in between.
    /// </para>
    /// </remarks>
    [Cache]
    public sealed class Session : RestApiSession
    {
        /// <summary>
        /// The stable name the audit log records authentication events under.
        /// </summary>
        private const string Agent = "kleenestar.session";

        /// <summary>
        /// The reason recorded when the issuer answers no credentials; the cause is in the server log.
        /// </summary>
        private const string UnissuedReason = "Credentials could not be issued";

        /// <summary>
        /// What the second factor has to say to a request, by request: the endpoint is one
        /// shared instance, so nothing about a caller may be stored on it.
        /// </summary>
        private readonly ConditionalWeakTable<IRequest, SecondFactorSessionResult> _answers = new();

        /// <summary>
        /// Signs an account in with its password and, where one is demanded, its second factor.
        /// </summary>
        /// <param name="request">The request, with <c>username</c>, <c>password</c>,
        /// <c>rememberMe</c> and <c>code</c> in its body.</param>
        /// <returns>200 with the credentials; 401 with <c>secondFactor</c> when the password was
        /// accepted and a code or a setup is missing; 401 otherwise.</returns>
        [Method(RequestMethod.POST)]
        public override IResponse Authenticate(IRequest request)
        {
            var response = base.Authenticate(request);

            return _answers.TryGetValue(request, out var answer) ? answer.ToResponse() : response;
        }

        /// <summary>
        /// Validates the provided credentials.
        /// </summary>
        /// <remarks>
        /// Both outcomes are audited, and the failed one matters more. An installation that only
        /// records who got in cannot tell an ordinary morning from somebody working through a
        /// password list, and the sequence of refusals is the only trace such an attempt leaves.
        /// The username is recorded as a structured delta rather than being folded into a
        /// sentence, so "every attempt against this account" is a query rather than a text
        /// search; the password never reaches the log in any form.
        /// </remarks>
        /// <param name="username">The username to validate.</param>
        /// <param name="password">The password to validate.</param>
        /// <returns>The authenticated identity if valid; otherwise, null.</returns>
        protected override IIdentity ValidateCredentials(string username, string password)
        {
            // the stored account is what is answered, because it is what the session then
            // carries: everything per-user in the application reads the signed-in identity back
            // off the session, so a fabricated one would sign every comment, like and
            // preference of the session with a person who does not exist. An unknown name and a
            // wrong password are refused alike, which is also what makes the framework's lockout
            // counting mean anything.
            var identity = Authenticate(username, password);

            // an accepted password is recorded once the sign-in is complete
            if (identity is null)
            {
                RecordSignIn(username, null);
            }

            return identity;
        }

        /// <summary>
        /// Issues the credentials a verified sign-in is carried by - after the second factor,
        /// where one is demanded - and audits how the sign-in ended.
        /// </summary>
        /// <remarks>
        /// <see cref="RestApiSession.EstablishIdentity"/> answers <see langword="null"/> when the
        /// token issuer cannot sign (for example without a usable <c>WebExpress:Authentication</c>
        /// section) and writes the cause to the server log. The caller receives the failed
        /// sign-in response; the audit log receives a critical <see cref="AuditAction.SignInFailed"/>
        /// event for the account whose credentials were accepted.
        /// </remarks>
        /// <param name="identity">The account the credentials belong to.</param>
        /// <param name="request">The request the sign-in was made with.</param>
        /// <param name="rememberMe">Whether the browser keeps the credentials beyond its session.</param>
        /// <returns>The issued credentials, or null when they could not be issued.</returns>
        protected override IdentityTokenPair EstablishIdentity(IIdentity identity, IRequest request, bool rememberMe = true)
        {
            // the stored account decides; an identity that is none gets no credentials
            var account = identity is null ? null : CoreHub.IdentityManager.GetIdentity(identity.Id);

            if (account is null || !PassSecondFactor(account, request))
            {
                return null;
            }

            var tokens = base.EstablishIdentity(identity, request, rememberMe);

            if (tokens is null)
            {
                _answers.Remove(request);
                RecordSignInFailure(identity, UnissuedReason);

                return null;
            }

            RecordSignIn(account.UserName ?? account.Email ?? account.Name, account);

            return tokens;
        }

        /// <summary>
        /// Checks the second factor of a sign-in whose password was accepted.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <param name="request">The request.</param>
        /// <returns><see langword="true"/> when the credentials may be issued; otherwise the
        /// answer says what is missing.</returns>
        private bool PassSecondFactor(IdentityEntity account, IRequest request)
        {
            var manager = CoreHub.SecondFactorManager;
            var demand = manager.GetDemand(account);

            if (demand == SecondFactorDemand.None)
            {
                return true;
            }

            var code = ReadText(request, "code");
            var setup = ReadText(request, "setup");

            if (string.IsNullOrWhiteSpace(code))
            {
                return Ask(account, request, demand, null);
            }

            // a code for a setup that another window completed belongs to a QR code that is worth
            // nothing any more; it is no guess at the second factor now in force
            var result = demand == SecondFactorDemand.Setup ? manager.Confirm(account.Id, setup, code)
                : string.IsNullOrWhiteSpace(setup) ? manager.Verify(account.Id, code)
                : new SecondFactorResult(SecondFactorOutcome.Superseded);

            if (!result.Succeeded)
            {
                return Ask(account, request, demand, result);
            }

            if (result.RecoveryCodes is { Count: > 0 })
            {
                _answers.AddOrUpdate(request, new SecondFactorSessionResult
                {
                    Success = true,
                    Message = I18N.Translate(request, "webexpress.webapp:login.success"),
                    RecoveryCodes = result.RecoveryCodes
                });
            }

            return true;
        }

        /// <summary>
        /// Answers what a sign-in is missing.
        /// </summary>
        /// <remarks>
        /// The secret of a setup is answered when the setup begins and never again: a wrong code
        /// keeps the setup the caller already sees. A setup begins anew with every request that
        /// brings no code, and when the one the caller sees is not the pending one any more.
        /// </remarks>
        /// <param name="account">The account.</param>
        /// <param name="request">The request.</param>
        /// <param name="demand">What is demanded.</param>
        /// <param name="refusal">Why the offered code was refused, or <see langword="null"/>.</param>
        /// <returns>Always <see langword="false"/>.</returns>
        private bool Ask(IdentityEntity account, IRequest request, SecondFactorDemand demand, SecondFactorResult refusal)
        {
            var answer = new SecondFactorSessionResult
            {
                Step = demand == SecondFactorDemand.Code ? SecondFactorSessionResult.CodeStep : SecondFactorSessionResult.SetupStep
            };

            if (demand == SecondFactorDemand.Setup && refusal is null or { Outcome: SecondFactorOutcome.NotSetUp or SecondFactorOutcome.Superseded })
            {
                try
                {
                    var setup = CoreHub.SecondFactorManager.Begin(account.Id);

                    answer.Secret = setup?.Secret;
                    answer.Uri = setup?.Uri;
                    answer.Setup = setup?.Id;
                }
                catch (InvalidOperationException ex)
                {
                    // the installation has no usable key to encrypt the secret with
                    CoreHub.ComponentHub?.LogManager?.DefaultLog?.Exception(ex);
                    RecordSignInFailure(account, UnissuedReason);

                    return false;
                }
            }

            answer.Message = refusal?.Outcome switch
            {
                null or SecondFactorOutcome.NotSetUp => I18N.Translate(request, demand == SecondFactorDemand.Code
                    ? "kleenestar.core:secondfactor.signin.code"
                    : "kleenestar.core:secondfactor.signin.setup"),
                SecondFactorOutcome.Superseded => I18N.Translate(request, demand == SecondFactorDemand.Code
                    ? "kleenestar.core:secondfactor.signin.completed"
                    : "kleenestar.core:secondfactor.signin.superseded"),
                _ => SecondFactorAnswer.Describe(request, refusal)
            };

            _answers.AddOrUpdate(request, answer);
            RecordSecondFactor(account, refusal);

            return false;
        }

        /// <summary>
        /// Reads a text a sign-in was sent with.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="name">The name of the text.</param>
        /// <returns>The text, or <see langword="null"/>.</returns>
        private static string ReadText(IRequest request, string name)
        {
            // the base parsed the body before the password was checked, so it is a document
            using var document = JsonDocument.Parse((request as Request).Content);

            return document.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        /// <summary>
        /// Records that a sign-in stopped at the second factor.
        /// </summary>
        /// <remarks>
        /// Somebody knew the password. A request for the code that no sign-in follows is the
        /// trace a stolen password leaves, so it is recorded too - as information, because every
        /// ordinary sign-in passes here.
        /// </remarks>
        /// <param name="account">The account.</param>
        /// <param name="refusal">Why the offered code was refused, or <see langword="null"/>
        /// when none was offered.</param>
        private static void RecordSecondFactor(IdentityEntity account, SecondFactorResult refusal)
        {
            using var activity = CoreHub.AuditManager.BeginActivity(AuditOrigin.User, account.Id, Agent);

            CoreHub.AuditManager.Record
            (
                AuditCategory.Security,
                refusal is null ? AuditAction.SecondFactorRequested : AuditAction.SignInFailed,
                new AuditTarget(AuditTargetType.Identity, account.Id, account.UserName ?? account.Name),
                refusal is null ? null : [AuditDelta.Added("reason", $"Second factor: {refusal.Outcome}", AuditValueKind.Text)],
                refusal is null ? AuditOutcome.Succeeded : AuditOutcome.Failed,
                refusal is null ? AuditSeverity.Info : AuditSeverity.Warning
            );
        }

        /// <summary>
        /// Ends the session and records that its owner ended it deliberately.
        /// </summary>
        /// <remarks>
        /// A sign-out is worth recording for the same reason a sign-in is: it bounds the window
        /// during which actions could be attributed to that session. Without it, the log says
        /// when somebody arrived and never says when they left.
        /// <para>
        /// The <c>DELETE</c> attribute has to be repeated here: the framework routes a verb to the
        /// method that declares it, and an override that does not declare it again leaves the
        /// endpoint answering "The method 'DELETE' is not supported" - the sign-out button then
        /// redirects as though it worked, and the caller stays signed in.
        /// </para>
        /// </remarks>
        /// <param name="request">The request that ends the session.</param>
        /// <returns>The response of the base implementation.</returns>
        [Method(RequestMethod.DELETE)]
        public override IResponse Logout(IRequest request)
        {
            var identityId = ResolveIdentityId(request);

            using (var activity = CoreHub.AuditManager.BeginActivity(AuditOrigin.User, identityId, Agent, request?.RemoteEndPoint?.ToString()))
            {
                CoreHub.AuditManager.Record
                (
                    AuditCategory.Security,
                    AuditAction.SignedOut,
                    new AuditTarget(AuditTargetType.Session, identityId == Guid.Empty ? null : identityId),
                    null,
                    AuditOutcome.Succeeded,
                    AuditSeverity.Info
                );
            }

            // the framework revokes the grant; the session list forgets it, so the device does
            // not linger on the profile as though it were still signed in
            var grant = CoreHub.SessionManager?.GetCurrentCredential(request)?.GrantId;
            var response = base.Logout(request);

            CoreHub.IdentitySessionManager?.End(grant);

            return response;
        }

        /// <summary>
        /// Records an authentication attempt.
        /// </summary>
        /// <remarks>
        /// A rejected credential names nobody, so the event carries no actor - which is itself
        /// the useful fact, and the reason the username lives in a delta instead. Recording a
        /// guess as though it had been made by the account it guessed at would attribute an
        /// attack to its victim.
        /// </remarks>
        /// <param name="username">The username the attempt was made with.</param>
        /// <param name="identity">The account the name resolved to, or <see langword="null"/>
        /// when it named none - which is what makes the attempt a failed one.</param>
        private static void RecordSignIn(string username, IdentityEntity identity)
        {
            var succeeded = identity is not null;

            using var activity = CoreHub.AuditManager.BeginActivity
            (
                AuditOrigin.User,
                identity?.Id ?? Guid.Empty,
                Agent
            );

            CoreHub.AuditManager.Record
            (
                AuditCategory.Security,
                succeeded ? AuditAction.SignedIn : AuditAction.SignInFailed,
                new AuditTarget(AuditTargetType.Identity, identity?.Id, username),
                [AuditDelta.Added("username", username, AuditValueKind.Text)],
                succeeded ? AuditOutcome.Succeeded : AuditOutcome.Failed,
                succeeded ? AuditSeverity.Notice : AuditSeverity.Warning
            );
        }

        /// <summary>
        /// Records a sign-in that was refused after the credentials had been accepted.
        /// </summary>
        /// <remarks>
        /// The attempt named a real account and still ended without a credential, so the event
        /// names that account and carries the reason as a delta. It is critical rather
        /// than a warning: a failed password is one person's bad morning, an installation that
        /// cannot issue credentials is everybody's.
        /// </remarks>
        /// <param name="identity">The account the sign-in was made for.</param>
        /// <param name="reason">The reason recorded as the <c>reason</c> delta.</param>
        private static void RecordSignInFailure(IIdentity identity, string reason)
        {
            using var activity = CoreHub.AuditManager.BeginActivity
            (
                AuditOrigin.User,
                identity?.Id ?? Guid.Empty,
                Agent
            );

            CoreHub.AuditManager.Record
            (
                AuditCategory.Security,
                AuditAction.SignInFailed,
                new AuditTarget(AuditTargetType.Identity, identity?.Id, identity?.Name),
                [AuditDelta.Added("reason", reason, AuditValueKind.Text)],
                AuditOutcome.Failed,
                AuditSeverity.Critical
            );
        }

        /// <summary>
        /// Authenticates the stored account a username names, so a successful sign-in is
        /// attributed to a durable id rather than to a string.
        /// </summary>
        /// <param name="username">The username.</param>
        /// <param name="password">The password.</param>
        /// <returns>The identity, or <see langword="null"/> when the name names none or the
        /// password does not authenticate it.</returns>
        private static IdentityEntity Authenticate(string username, string password)
        {
            try
            {
                return CoreHub.CredentialManager?.Authenticate(username, password);
            }
            catch (Exception)
            {
                // an unresolvable name still produces an event naming the credential that was
                // used, which is more than enough to reconstruct the attempt
                return null;
            }
        }

        /// <summary>
        /// Resolves the identity the request is served for, or <see cref="Guid.Empty"/>.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The identity id.</returns>
        private static Guid ResolveIdentityId(IRequest request)
        {
            try
            {
                return CoreHub.SessionManager?.GetCurrentIdentityId(request) ?? Guid.Empty;
            }
            catch (Exception)
            {
                return Guid.Empty;
            }
        }
    }
}
