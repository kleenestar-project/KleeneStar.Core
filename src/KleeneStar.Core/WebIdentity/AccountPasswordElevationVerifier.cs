using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebElevation;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// Asks the signed-in user for their password again before a privileged action runs - a
    /// setting page, for instance - and checks it the way the sign-in does: through the
    /// <see cref="IAuthenticationSource"/> the account names.
    /// </summary>
    /// <remarks>
    /// It replaces the framework's <see cref="PasswordElevationVerifier"/> (same method id):
    /// that one asks the application's local identity providers, and KleeneStar keeps no
    /// directory there; its accounts are the stored <see cref="Identity"/> rows. Only the
    /// account that signed in is checked, by its id, never by a name the caller types. An
    /// account whose source takes no password (OpenID Connect) is not served: it confirms
    /// nothing that asks for a credential unless a plugin adds a verifier for it. The
    /// framework throttles failed proofs per identity before this verifier is asked.
    /// </remarks>
    public sealed class AccountPasswordElevationVerifier : IElevationVerifier
    {
        /// <summary>
        /// Gets the method id the caller picks the verifier by: the framework's password method.
        /// </summary>
        public string Method => PasswordElevationVerifier.MethodId;

        /// <summary>
        /// Gets the name the prompt shows for the method.
        /// </summary>
        public string Name => "webexpress.webcore:elevation.method.password";

        /// <summary>
        /// Gets the level a successful proof reaches: knowledge of the credential.
        /// </summary>
        public ElevationAssurance Assurance => ElevationAssurance.Credential;

        /// <summary>
        /// Gets the inputs the caller is asked for: the password.
        /// </summary>
        public IEnumerable<ElevationPromptField> Fields =>
            [new ElevationPromptField(PasswordElevationVerifier.PasswordField, "password", "webexpress.webcore:elevation.field.password")];

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public AccountPasswordElevationVerifier()
        {
        }

        /// <summary>
        /// Serves an active account whose source checks a password.
        /// </summary>
        /// <param name="context">The caller and the action.</param>
        /// <returns><see langword="true"/> when the password of the account can be checked.</returns>
        public bool CanVerify(ElevationVerificationContext context)
        {
            return Resolve(context).Source is not null;
        }

        /// <summary>
        /// Checks the password for the account that signed in.
        /// </summary>
        /// <param name="context">The caller and the action.</param>
        /// <param name="proof">The password under <see cref="PasswordElevationVerifier.PasswordField"/>.</param>
        /// <returns><see langword="true"/> when the password belongs to the signed-in account.</returns>
        public bool Verify(ElevationVerificationContext context, IReadOnlyDictionary<string, string> proof)
        {
            var (account, source) = Resolve(context);

            if (source is null
                || proof is null
                || !proof.TryGetValue(PasswordElevationVerifier.PasswordField, out var password)
                || string.IsNullOrEmpty(password)
                || password.Length > WebManager.ICredentialManager.MaximumLength)
            {
                return false;
            }

            return source.VerifyPassword(account, password);
        }

        /// <summary>
        /// Finds the stored account of the caller and the source that checks its password.
        /// </summary>
        /// <param name="context">The caller and the action.</param>
        /// <returns>The account and its source, or nulls when no password of the caller can be checked.</returns>
        private static (Identity Account, IAuthenticationSource Source) Resolve(ElevationVerificationContext context)
        {
            var id = context?.Identity?.Id ?? Guid.Empty;

            // Guid.Empty is nobody: there is no password to ask for
            var account = id == Guid.Empty ? null : CoreHub.IdentityManager?.GetIdentity(id);

            if (account is null || account.State != IdentityState.Active)
            {
                return (null, null);
            }

            var source = CoreHub.AuthenticationSourceManager?.Resolve(account);

            return source is not null && source.AcceptsPassword
                ? (account, source)
                : (null, null);
        }
    }
}
