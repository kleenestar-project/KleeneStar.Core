using KleeneStar.Core.WebIdentity;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Owns the second factor of the internal accounts: the codes of an authenticator app, the
    /// recovery codes that stand in for a lost device, and whether the installation demands it.
    /// </summary>
    /// <remarks>
    /// A secret and the recovery codes are handed out exactly once, when they are created; the
    /// database holds the secret encrypted (<see cref="SecondFactorSecret"/>) and the codes
    /// hashed. The audit log hears of what happened, never of a code. A secret that cannot be
    /// read - the key of the installation was replaced - accepts no code, so the account is as
    /// closed as before; its recovery codes still work.
    /// </remarks>
    public sealed class SecondFactorManager : ISecondFactorManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>
        /// An event that fires when an account's second factor was set up or moved to another
        /// device.
        /// </summary>
        public event EventHandler<Identity> SecondFactorActivated;

        /// <summary>
        /// An event that fires when an account's second factor was removed.
        /// </summary>
        public event EventHandler<Identity> SecondFactorRemoved;

        /// <summary>
        /// An event that fires when an account was given new recovery codes for a second factor
        /// that stays.
        /// </summary>
        public event EventHandler<Identity> RecoveryCodesIssued;

        /// <summary>
        /// An event that fires when a recovery code was used.
        /// </summary>
        public event EventHandler<Identity> RecoveryCodeUsed;

        /// <summary>
        /// An event that fires when the installation began or ceased to demand a second factor.
        /// </summary>
        public event EventHandler<SignInPolicy> PolicyChanged;

        /// <summary>
        /// Gets or sets the clock the codes are checked against.
        /// </summary>
        internal TimeProvider Clock { get; set; } = TimeProvider.System;

        /// <summary>
        /// Initializes a new instance of the class. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The reference to the context of the host.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via Reflection.")]
        private SecondFactorManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <summary>
        /// Determines whether an account can have a second factor here: an active account whose
        /// password is kept here. The sign-in of any other belongs to its external source.
        /// </summary>
        /// <param name="account">The account. May be null.</param>
        /// <returns><see langword="true"/> when it can.</returns>
        public bool Applies(Identity account)
        {
            return account is not null
                && account.State == IdentityState.Active
                && CoreHub.AuthenticationSourceManager.ManagesPassword(account);
        }

        /// <summary>
        /// Gets whether the installation demands a second factor of every internal account.
        /// </summary>
        /// <returns><see langword="true"/> when it does.</returns>
        public bool IsRequired()
        {
            return ModelHub.GetSignInPolicy().SecondFactorRequired;
        }

        /// <summary>
        /// Demands a second factor of every internal account, or ceases to.
        /// </summary>
        /// <remarks>
        /// Switching it on ends the sessions of the accounts that have none; they set it up with
        /// the next sign-in. An internal administrator needs one first: it proves that the app,
        /// the clock of the server and the key of the installation work together before everybody
        /// depends on them.
        /// </remarks>
        /// <param name="required">Whether it is demanded.</param>
        /// <param name="actorId">The administrator deciding it.</param>
        /// <returns><see cref="SecondFactorOutcome.NotSetUp"/> when the administrator has none.</returns>
        public SecondFactorResult SetRequired(bool required, Guid actorId)
        {
            if (required == IsRequired())
            {
                return new SecondFactorResult(SecondFactorOutcome.Succeeded);
            }

            var actor = actorId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(actorId);

            if (required && Applies(actor) && !IsActive(actorId))
            {
                return new SecondFactorResult(SecondFactorOutcome.NotSetUp);
            }

            var policy = ModelHub.SetSecondFactorRequired(required);

            PolicyChanged?.Invoke(this, policy);

            if (required)
            {
                var protectedIds = GetProtectedIdentityIds();

                foreach (var account in CoreHub.IdentityManager.GetIdentities(new Query<Identity>())
                    .Where(x => !protectedIds.Contains(x.Id))
                    .Where(Applies)
                    .ToList())
                {
                    CoreHub.IdentitySessionManager.RevokeAll(account.Id);
                }
            }

            return new SecondFactorResult(SecondFactorOutcome.Succeeded);
        }

        /// <summary>
        /// Returns what a sign-in still has to bring once the password was accepted.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <returns>What is demanded.</returns>
        public SecondFactorDemand GetDemand(Identity account)
        {
            if (!Applies(account))
            {
                return SecondFactorDemand.None;
            }

            return IsActive(account.Id)
                ? SecondFactorDemand.Code
                : IsRequired() ? SecondFactorDemand.Setup : SecondFactorDemand.None;
        }

        /// <summary>
        /// Determines whether an account is signed in without the second factor the installation
        /// demands.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns><see langword="true"/> when its session must end.</returns>
        public bool LacksRequired(Guid identityId)
        {
            return IsRequired() && GetDemand(CoreHub.IdentityManager.GetIdentity(identityId)) == SecondFactorDemand.Setup;
        }

        /// <summary>
        /// Returns what the owner is shown about the second factor.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The state.</returns>
        public SecondFactorState GetState(Guid identityId)
        {
            var factor = Find(identityId);

            return factor?.IsActive() == true
                ? new SecondFactorState(true, factor.Activated, factor.RecoveryCodes.Count(x => x.Used is null))
                : new SecondFactorState(false, null, 0);
        }

        /// <summary>
        /// Determines whether an account has a second factor.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns><see langword="true"/> when the sign-in asks for a code.</returns>
        public bool IsActive(Guid identityId)
        {
            return Find(identityId)?.IsActive() == true;
        }

        /// <summary>
        /// Returns the accounts that have a second factor.
        /// </summary>
        /// <returns>The ids of the accounts.</returns>
        public IReadOnlySet<Guid> GetProtectedIdentityIds()
        {
            return ModelHub.GetSecondFactorIdentityIds();
        }

        /// <summary>
        /// Begins a setup. A second factor in force keeps working until the setup is confirmed;
        /// an earlier setup that was not confirmed is dropped.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>What the authenticator app needs, or <see langword="null"/> when the account
        /// can have no second factor.</returns>
        public SecondFactorSetup Begin(Guid identityId)
        {
            var account = FindAccount(identityId);

            if (account is null)
            {
                return null;
            }

            var secret = TimeBasedCode.CreateSecret();

            var pending = SecondFactorSecret.Protect(secret, identityId, CoreHub.SecondFactorSettings.GetKey());

            ModelHub.SetPendingSecondFactor(identityId, pending);

            var login = !string.IsNullOrWhiteSpace(account.UserName) ? account.UserName : account.Email;

            return new SecondFactorSetup(TimeBasedCode.ToBase32(secret), TimeBasedCode.ToUri(secret, Issuer(), login), SetupId(pending));
        }

        /// <summary>
        /// Confirms a setup with a code of the authenticator app and puts it in force.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="setupId">The setup the caller shows (<see cref="SecondFactorSetup.Id"/>).
        /// Another one than the last begun is refused as
        /// <see cref="SecondFactorOutcome.Superseded"/> and costs no attempt.</param>
        /// <param name="code">The code.</param>
        /// <returns>The outcome, with the recovery codes.</returns>
        public SecondFactorResult Confirm(Guid identityId, string setupId, string code)
        {
            var account = FindAccount(identityId);

            if (account is null)
            {
                return new SecondFactorResult(SecondFactorOutcome.NotApplicable);
            }

            var factor = Find(identityId);

            if (string.IsNullOrWhiteSpace(setupId))
            {
                return new SecondFactorResult(SecondFactorOutcome.NotSetUp);
            }

            // begun anew or completed in another window: the code of this one's QR code can only
            // be wrong, so it is not counted as a guess
            if (string.IsNullOrEmpty(factor?.PendingSecret) || !string.Equals(SetupId(factor.PendingSecret), setupId.Trim(), StringComparison.Ordinal))
            {
                return new SecondFactorResult(SecondFactorOutcome.Superseded);
            }

            var digits = Digits(code);

            if (digits.Length == 0)
            {
                return new SecondFactorResult(SecondFactorOutcome.WrongCode);
            }

            // a setup is guarded like a check: whoever holds a session but never saw the secret
            // must not guess their way to a set of recovery codes
            var now = Clock.GetUtcNow();

            if (Reserve(identityId, now) is { } refusal)
            {
                return refusal;
            }

            var secret = SecondFactorSecret.Unprotect(factor.PendingSecret, identityId, CoreHub.SecondFactorSettings.GetKey());

            if (TimeBasedCode.Match(secret, digits, now) is not { } step)
            {
                return new SecondFactorResult(SecondFactorOutcome.WrongCode);
            }

            var codes = CreateRecoveryCodes();

            if (!ModelHub.ActivateSecondFactor(identityId, factor.PendingSecret, step, HashAll(codes, factor.Id), now.UtcDateTime))
            {
                return new SecondFactorResult(SecondFactorOutcome.Superseded);
            }

            SecondFactorActivated?.Invoke(this, account);

            return new SecondFactorResult(SecondFactorOutcome.Succeeded, codes);
        }

        /// <summary>
        /// Checks a code of the authenticator app or a recovery code, and spends it.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="code">The code; spaces and hyphens are ignored.</param>
        /// <returns>The outcome.</returns>
        public SecondFactorResult Verify(Guid identityId, string code)
        {
            var account = FindAccount(identityId);

            if (account is null)
            {
                return new SecondFactorResult(SecondFactorOutcome.NotApplicable);
            }

            var factor = Find(identityId);

            if (factor?.IsActive() != true)
            {
                return new SecondFactorResult(SecondFactorOutcome.NotSetUp);
            }

            var digits = Digits(code);

            // a code that cannot be one is no guess and costs none
            if (digits.Length is not (TimeBasedCode.Digits or ISecondFactorManager.RecoveryCodeLength))
            {
                return new SecondFactorResult(SecondFactorOutcome.WrongCode);
            }

            var now = Clock.GetUtcNow();

            if (Reserve(identityId, now) is { } refusal)
            {
                return refusal;
            }

            if (digits.Length == ISecondFactorManager.RecoveryCodeLength)
            {
                if (!ModelHub.SpendRecoveryCode(identityId, SecondFactorSecret.HashRecoveryCode(digits, factor.Id), now.UtcDateTime))
                {
                    return new SecondFactorResult(SecondFactorOutcome.WrongCode);
                }

                RecoveryCodeUsed?.Invoke(this, account);

                return new SecondFactorResult(SecondFactorOutcome.Succeeded);
            }

            var secret = SecondFactorSecret.Unprotect(factor.Secret, identityId, CoreHub.SecondFactorSettings.GetKey());

            if (secret is null)
            {
                (_componentHub ?? CoreHub.ComponentHub)?.LogManager?.DefaultLog?.Error
                (
                    $"The second factor of the account '{account.Id}' cannot be read: it was encrypted with another key. Enter the former signing key as Plugins:kleenestar.core:{SecondFactorSettings.Section}:{nameof(SecondFactorSettings.SecretKey)}, or let the account use a recovery code."
                );
            }

            return TimeBasedCode.Match(secret, digits, now) is { } step && ModelHub.SpendSecondFactorStep(identityId, factor.Secret, step)
                ? new SecondFactorResult(SecondFactorOutcome.Succeeded)
                : new SecondFactorResult(SecondFactorOutcome.WrongCode);
        }

        /// <summary>
        /// Issues new recovery codes; the earlier ones stop working.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The outcome, with the recovery codes.</returns>
        public SecondFactorResult RenewRecoveryCodes(Guid identityId)
        {
            var account = FindAccount(identityId);

            if (account is null)
            {
                return new SecondFactorResult(SecondFactorOutcome.NotApplicable);
            }

            var factor = Find(identityId);
            var codes = CreateRecoveryCodes();

            if (factor?.IsActive() != true || !ModelHub.ReplaceRecoveryCodes(identityId, HashAll(codes, factor.Id)))
            {
                return new SecondFactorResult(SecondFactorOutcome.NotSetUp);
            }

            RecoveryCodesIssued?.Invoke(this, account);

            return new SecondFactorResult(SecondFactorOutcome.Succeeded, codes);
        }

        /// <summary>
        /// Removes the second factor on behalf of its owner. Refused while the installation
        /// demands one.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The outcome.</returns>
        public SecondFactorResult Remove(Guid identityId)
        {
            var account = FindAccount(identityId);

            if (account is null)
            {
                return new SecondFactorResult(SecondFactorOutcome.NotApplicable);
            }

            if (IsRequired())
            {
                return new SecondFactorResult(SecondFactorOutcome.Required);
            }

            return RemoveFactor(account);
        }

        /// <summary>
        /// Removes the second factor of an account whose owner lost it, on behalf of an
        /// administrator, and ends the account's sessions.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The outcome.</returns>
        public SecondFactorResult Reset(Guid identityId)
        {
            var account = identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId);

            if (account is null)
            {
                return new SecondFactorResult(SecondFactorOutcome.NotApplicable);
            }

            var result = RemoveFactor(account);

            if (result.Succeeded)
            {
                // the device may be in somebody else's hands, and with it a session
                CoreHub.IdentitySessionManager.RevokeAll(identityId);
            }

            return result;
        }

        /// <summary>
        /// Drops the second factor of an account whose sign-in moved to another source.
        /// </summary>
        /// <param name="identityId">The account.</param>
        public void Drop(Guid identityId)
        {
            if (ModelHub.RemoveSecondFactor(identityId))
            {
                NotifyRemoved(CoreHub.IdentityManager.GetIdentity(identityId));
            }
        }

        /// <summary>
        /// Tells the listeners that the recovery link of the administrator account removed its
        /// second factor.
        /// </summary>
        /// <param name="account">The account.</param>
        public void NotifyRemoved(Identity account)
        {
            if (account is not null)
            {
                SecondFactorRemoved?.Invoke(this, account);
            }
        }

        /// <summary>
        /// Computes how long a number of attempts without an accepted code locks the check.
        /// </summary>
        /// <param name="attempts">The number of attempts.</param>
        /// <returns>The time, or <see langword="null"/> when it locks nothing.</returns>
        internal static TimeSpan? LockFor(int attempts)
        {
            if (attempts <= 0 || attempts % ISecondFactorManager.AttemptsPerLock != 0)
            {
                return null;
            }

            // seven doublings pass the longest lock, so the power never grows beyond it
            var doublings = Math.Min(attempts / ISecondFactorManager.AttemptsPerLock - 1, 7);
            var span = ISecondFactorManager.FirstLock * Math.Pow(2, doublings);

            return span < ISecondFactorManager.LongestLock ? span : ISecondFactorManager.LongestLock;
        }

        /// <summary>
        /// Counts an attempt before its code is looked at.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="now">The current point in time.</param>
        /// <returns><see langword="null"/> when the code may be looked at, otherwise the refusal.</returns>
        private static SecondFactorResult Reserve(Guid identityId, DateTimeOffset now)
        {
            if (ModelHub.ReserveSecondFactorAttempt(identityId, now.UtcDateTime, LockFor))
            {
                return null;
            }

            return Find(identityId)?.LockedUntil is { } until && until > now.UtcDateTime
                ? new SecondFactorResult(SecondFactorOutcome.Locked, LockedUntil: DateTime.SpecifyKind(until, DateTimeKind.Utc))
                : new SecondFactorResult(SecondFactorOutcome.NotSetUp);
        }

        /// <summary>
        /// Removes the second factor of an account and tells the listeners.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <returns>The outcome.</returns>
        private SecondFactorResult RemoveFactor(Identity account)
        {
            if (!ModelHub.RemoveSecondFactor(account.Id))
            {
                return new SecondFactorResult(SecondFactorOutcome.NotSetUp);
            }

            SecondFactorRemoved?.Invoke(this, account);

            return new SecondFactorResult(SecondFactorOutcome.Succeeded);
        }

        /// <summary>
        /// Returns an account that can have a second factor.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The account, or <see langword="null"/>.</returns>
        private Identity FindAccount(Guid identityId)
        {
            var account = identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId);

            return Applies(account) ? account : null;
        }

        /// <summary>
        /// Returns the stored second factor of an account.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The second factor, or <see langword="null"/>.</returns>
        private static SecondFactor Find(Guid identityId)
        {
            return identityId == Guid.Empty ? null : ModelHub.GetSecondFactor(identityId);
        }

        /// <summary>
        /// Returns the name the authenticator app lists the account under: the title of the
        /// installation.
        /// </summary>
        /// <returns>The name.</returns>
        private static string Issuer()
        {
            var title = CoreHub.BrandingManager?.GetBranding()?.Title;

            return string.IsNullOrWhiteSpace(title) ? "KleeneStar" : title.Trim();
        }

        /// <summary>
        /// Names a setup by what is stored of it. The stored secret is encrypted under a nonce of
        /// its own, so two setups never share a name and the name tells nothing of the secret.
        /// </summary>
        /// <param name="pendingSecret">The encrypted secret that waits to be confirmed.</param>
        /// <returns>The name.</returns>
        private static string SetupId(string pendingSecret)
        {
            return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(pendingSecret)))[..32];
        }

        /// <summary>
        /// Creates a set of recovery codes. They are made of digits alone, because the prompt of
        /// a confirmation shows a numeric keypad.
        /// </summary>
        /// <returns>The codes, in groups of four digits.</returns>
        private static List<string> CreateRecoveryCodes()
        {
            var codes = new HashSet<string>(StringComparer.Ordinal);

            while (codes.Count < ISecondFactorManager.RecoveryCodeCount)
            {
                codes.Add(string.Join('-', Enumerable.Range(0, ISecondFactorManager.RecoveryCodeLength / 4)
                    .Select(_ => RandomNumberGenerator.GetInt32(10_000).ToString("D4", CultureInfo.InvariantCulture))));
            }

            return [.. codes];
        }

        /// <summary>
        /// Hashes recovery codes for the database.
        /// </summary>
        /// <param name="codes">The codes.</param>
        /// <param name="factorId">The second factor they stand in for.</param>
        /// <returns>The hashes.</returns>
        private static List<string> HashAll(IEnumerable<string> codes, Guid factorId)
        {
            return [.. codes.Select(x => SecondFactorSecret.HashRecoveryCode(Digits(x), factorId))];
        }

        /// <summary>
        /// Reads a code the way people type it: spaces and hyphens separate its groups.
        /// </summary>
        /// <param name="code">The typed text.</param>
        /// <returns>The digits, or an empty text when it carries anything else.</returns>
        private static string Digits(string code)
        {
            // an answer longer than any code is not worth reading
            if (string.IsNullOrEmpty(code) || code.Length > 64)
            {
                return string.Empty;
            }

            var digits = string.Concat(code.Where(x => !char.IsWhiteSpace(x) && x != '-'));

            return digits.All(char.IsAsciiDigit) ? digits : string.Empty;
        }

        /// <summary>
        /// Release of unmanaged resources reserved during use.
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
