using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Owns the second factor of the internal accounts: the codes of an authenticator app, the
    /// recovery codes that stand in for a lost device, and whether the installation demands it.
    /// </summary>
    public interface ISecondFactorManager : IComponentManager
    {
        /// <summary>
        /// The number of recovery codes an account is given.
        /// </summary>
        const int RecoveryCodeCount = 10;

        /// <summary>
        /// The number of digits of a recovery code.
        /// </summary>
        const int RecoveryCodeLength = 16;

        /// <summary>
        /// The number of wrong codes after which the check is locked.
        /// </summary>
        const int AttemptsPerLock = 5;

        /// <summary>
        /// How long the first lock lasts; each further one lasts twice as long.
        /// </summary>
        static readonly TimeSpan FirstLock = TimeSpan.FromMinutes(15);

        /// <summary>
        /// How long a lock lasts at most.
        /// </summary>
        static readonly TimeSpan LongestLock = TimeSpan.FromHours(24);

        /// <summary>
        /// An event that fires when an account's second factor was set up or moved to another
        /// device.
        /// </summary>
        event EventHandler<Identity> SecondFactorActivated;

        /// <summary>
        /// An event that fires when an account's second factor was removed.
        /// </summary>
        event EventHandler<Identity> SecondFactorRemoved;

        /// <summary>
        /// An event that fires when an account was given new recovery codes for a second factor
        /// that stays.
        /// </summary>
        event EventHandler<Identity> RecoveryCodesIssued;

        /// <summary>
        /// An event that fires when a recovery code was used.
        /// </summary>
        event EventHandler<Identity> RecoveryCodeUsed;

        /// <summary>
        /// An event that fires when the installation began or ceased to demand a second factor.
        /// </summary>
        event EventHandler<SignInPolicy> PolicyChanged;

        /// <summary>
        /// Determines whether an account can have a second factor here: an active account whose
        /// password is kept here. The sign-in of any other belongs to its external source.
        /// </summary>
        /// <param name="account">The account. May be null.</param>
        /// <returns><see langword="true"/> when it can.</returns>
        bool Applies(Identity account);

        /// <summary>
        /// Gets whether the installation demands a second factor of every internal account.
        /// </summary>
        /// <returns><see langword="true"/> when it does.</returns>
        bool IsRequired();

        /// <summary>
        /// Demands a second factor of every internal account, or ceases to.
        /// </summary>
        /// <remarks>
        /// Switching it on ends the sessions of the accounts that have none; they set it up with
        /// the next sign-in.
        /// </remarks>
        /// <param name="required">Whether it is demanded.</param>
        /// <param name="actorId">The administrator deciding it. An internal account must have a
        /// second factor of its own to switch it on.</param>
        /// <returns><see cref="SecondFactorOutcome.NotSetUp"/> when the administrator has none.</returns>
        SecondFactorResult SetRequired(bool required, Guid actorId);

        /// <summary>
        /// Returns what a sign-in still has to bring once the password was accepted.
        /// </summary>
        /// <param name="account">The account.</param>
        /// <returns>What is demanded.</returns>
        SecondFactorDemand GetDemand(Identity account);

        /// <summary>
        /// Determines whether an account is signed in without the second factor the installation
        /// demands.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns><see langword="true"/> when its session must end.</returns>
        bool LacksRequired(Guid identityId);

        /// <summary>
        /// Returns what the owner is shown about the second factor.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The state.</returns>
        SecondFactorState GetState(Guid identityId);

        /// <summary>
        /// Determines whether an account has a second factor.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns><see langword="true"/> when the sign-in asks for a code.</returns>
        bool IsActive(Guid identityId);

        /// <summary>
        /// Returns the accounts that have a second factor.
        /// </summary>
        /// <returns>The ids of the accounts.</returns>
        IReadOnlySet<Guid> GetProtectedIdentityIds();

        /// <summary>
        /// Begins a setup. A second factor in force keeps working until the setup is confirmed;
        /// an earlier setup that was not confirmed is dropped.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>What the authenticator app needs, or <see langword="null"/> when the account
        /// can have no second factor.</returns>
        SecondFactorSetup Begin(Guid identityId);

        /// <summary>
        /// Confirms a setup with a code of the authenticator app and puts it in force.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="setupId">The setup the caller shows (<see cref="SecondFactorSetup.Id"/>).
        /// Another one than the last begun is refused as
        /// <see cref="SecondFactorOutcome.Superseded"/> and costs no attempt.</param>
        /// <param name="code">The code.</param>
        /// <returns>The outcome, with the recovery codes.</returns>
        SecondFactorResult Confirm(Guid identityId, string setupId, string code);

        /// <summary>
        /// Checks a code of the authenticator app or a recovery code, and spends it.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <param name="code">The code; spaces and hyphens are ignored.</param>
        /// <returns>The outcome.</returns>
        SecondFactorResult Verify(Guid identityId, string code);

        /// <summary>
        /// Issues new recovery codes; the earlier ones stop working.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The outcome, with the recovery codes.</returns>
        SecondFactorResult RenewRecoveryCodes(Guid identityId);

        /// <summary>
        /// Removes the second factor on behalf of its owner. Refused while the installation
        /// demands one.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The outcome.</returns>
        SecondFactorResult Remove(Guid identityId);

        /// <summary>
        /// Removes the second factor of an account whose owner lost it, on behalf of an
        /// administrator, and ends the account's sessions.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The outcome.</returns>
        SecondFactorResult Reset(Guid identityId);

        /// <summary>
        /// Drops the second factor of an account whose sign-in moved to another source.
        /// </summary>
        /// <param name="identityId">The account.</param>
        void Drop(Guid identityId);

        /// <summary>
        /// Tells the listeners that the recovery link of the administrator account removed its
        /// second factor.
        /// </summary>
        /// <param name="account">The account.</param>
        void NotifyRemoved(Identity account);
    }
}
