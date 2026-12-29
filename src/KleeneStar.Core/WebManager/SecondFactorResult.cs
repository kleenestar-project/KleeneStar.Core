using System;
using System.Collections.Generic;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Names how an operation on a second factor ended.
    /// </summary>
    public enum SecondFactorOutcome
    {
        /// <summary>
        /// The operation did what it was asked.
        /// </summary>
        Succeeded,

        /// <summary>
        /// The account does not exist, is not active, or its sign-in belongs to an external
        /// source.
        /// </summary>
        NotApplicable,

        /// <summary>
        /// The account has no second factor, or no setup that could be confirmed.
        /// </summary>
        NotSetUp,

        /// <summary>
        /// The setup is no longer the one that waits to be confirmed: another window began a new
        /// one or completed it. The QR code the caller shows is worth nothing any more.
        /// </summary>
        Superseded,

        /// <summary>
        /// The code is missing, wrong, or was used before.
        /// </summary>
        WrongCode,

        /// <summary>
        /// Too many wrong codes were offered; none is looked at for a while.
        /// </summary>
        Locked,

        /// <summary>
        /// The installation demands a second factor, so it cannot be removed.
        /// </summary>
        Required
    }

    /// <summary>
    /// Names what a sign-in still has to bring once the password was accepted.
    /// </summary>
    public enum SecondFactorDemand
    {
        /// <summary>
        /// Nothing: the password signs the account in.
        /// </summary>
        None,

        /// <summary>
        /// A code of the authenticator app, or a recovery code.
        /// </summary>
        Code,

        /// <summary>
        /// A second factor has to be set up first, because the installation demands one.
        /// </summary>
        Setup
    }

    /// <summary>
    /// The result of an operation on a second factor.
    /// </summary>
    /// <param name="Outcome">How it ended.</param>
    /// <param name="RecoveryCodes">The recovery codes it issued; they are never shown again.</param>
    /// <param name="LockedUntil">The end of the lock, in UTC, when it is one.</param>
    public sealed record SecondFactorResult(SecondFactorOutcome Outcome, IReadOnlyList<string> RecoveryCodes = null, DateTime? LockedUntil = null)
    {
        /// <summary>
        /// Gets whether the operation succeeded.
        /// </summary>
        public bool Succeeded => Outcome == SecondFactorOutcome.Succeeded;
    }

    /// <summary>
    /// What an authenticator app needs to be set up.
    /// </summary>
    /// <param name="Secret">The secret, for typing it in.</param>
    /// <param name="Uri">The address the QR code carries.</param>
    /// <param name="Id">Names this setup when it is confirmed. It gives nothing of the secret
    /// away.</param>
    public sealed record SecondFactorSetup(string Secret, string Uri, string Id);

    /// <summary>
    /// What an account's owner is shown about the second factor.
    /// </summary>
    /// <param name="Active">Whether the sign-in asks for a code.</param>
    /// <param name="Activated">The date and time it was set up, in UTC.</param>
    /// <param name="RecoveryCodesLeft">The number of recovery codes that still work.</param>
    public sealed record SecondFactorState(bool Active, DateTime? Activated, int RecoveryCodesLeft);
}
