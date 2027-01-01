using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebElevation;

namespace KleeneStar.Core.WebIdentity
{
    /// <summary>
    /// Asks the signed-in user for a code of their authenticator app before a privileged action
    /// runs. A recovery code is accepted in its place.
    /// </summary>
    /// <remarks>
    /// It serves accounts that have a second factor, and only them. The framework offers the
    /// strongest method that serves the caller, so such an account confirms every privileged
    /// action with a code - the setting pages included - while every other account keeps
    /// confirming with its password (<see cref="AccountPasswordElevationVerifier"/>). The code
    /// is spent by the check, and wrong ones count towards the lock of the sign-in
    /// (<see cref="WebManager.ISecondFactorManager.Verify"/>).
    /// </remarks>
    public sealed class TotpElevationVerifier : IElevationVerifier
    {
        /// <summary>
        /// The method id the caller picks the verifier by.
        /// </summary>
        public const string MethodId = "totp";

        /// <summary>
        /// The name of the input that carries the code.
        /// </summary>
        public const string CodeField = "code";

        /// <summary>
        /// Gets the method id the caller picks the verifier by.
        /// </summary>
        public string Method => MethodId;

        /// <summary>
        /// Gets the name the prompt shows for the method.
        /// </summary>
        public string Name => "kleenestar.core:secondfactor.method";

        /// <summary>
        /// Gets the level a successful proof reaches: the sign-in knew the password, the code
        /// proves the device.
        /// </summary>
        public ElevationAssurance Assurance => ElevationAssurance.MultiFactor;

        /// <summary>
        /// Gets the inputs the caller is asked for: the code.
        /// </summary>
        public IEnumerable<ElevationPromptField> Fields =>
            [new ElevationPromptField(CodeField, "otp", "kleenestar.core:secondfactor.code.label")];

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public TotpElevationVerifier()
        {
        }

        /// <summary>
        /// Serves an internal account that has a second factor.
        /// </summary>
        /// <param name="context">The caller and the action.</param>
        /// <returns><see langword="true"/> when a code of the account can be checked.</returns>
        public bool CanVerify(ElevationVerificationContext context)
        {
            var id = context?.Identity?.Id ?? Guid.Empty;
            var account = id == Guid.Empty ? null : CoreHub.IdentityManager?.GetIdentity(id);

            return account is not null
                && CoreHub.SecondFactorManager.Applies(account)
                && CoreHub.SecondFactorManager.IsActive(id);
        }

        /// <summary>
        /// Checks the code for the account that signed in, and spends it.
        /// </summary>
        /// <param name="context">The caller and the action.</param>
        /// <param name="proof">The code under <see cref="CodeField"/>.</param>
        /// <returns><see langword="true"/> when the code belongs to the signed-in account.</returns>
        public bool Verify(ElevationVerificationContext context, IReadOnlyDictionary<string, string> proof)
        {
            return proof is not null
                && proof.TryGetValue(CodeField, out var code)
                && CanVerify(context)
                && CoreHub.SecondFactorManager.Verify(context.Identity.Id, code).Succeeded;
        }
    }
}
