using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebManager;
using KleeneStar.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WWW.Api._1_.Profile
{
    /// <summary>
    /// Changes the password of the calling identity, which proves itself by the current one;
    /// the endpoint of the password dialog on the security page
    /// (<see cref="WebFragment.Profile.ProfilePasswordModalFragment"/>).
    /// </summary>
    /// <remarks>
    /// The framework's <see cref="RestApiPasswordChange"/> takes
    /// <c>POST { currentPassword, newPassword, confirmPassword }</c>, makes the checks every
    /// server needs (the repetition, the minimum length, a lock after five wrong current
    /// passwords) and answers the dialog; this class says whose password it is and how it is
    /// checked and stored. It is the caller's, whatever the request names, and an external
    /// account has none here: its password lives with its source. The store goes through
    /// <see cref="ICredentialManager.ChangePassword"/>, which checks the current password once
    /// more in the same step, clears a required change and is audited.
    ///
    /// Earlier releases answered the password form at this address as a CRUD endpoint, with
    /// <c>PUT</c> or <c>PATCH</c> and the fields <c>CurrentPassword</c>, <c>NewPassword</c> and
    /// <c>ConfirmPassword</c> as JSON or form data. Both methods are kept (<see cref="Update"/>)
    /// and the framework reads those field names, so such callers keep working; what they get
    /// back is the answer of the framework (200 on success, a refusal naming the field with
    /// 400, 403, 422 or 429), and the <c>id</c> they sent is ignored as it always was.
    /// </remarks>
    [Cache]
    public sealed class Password : RestApiPasswordChange
    {
        /// <summary>
        /// Gets the minimum length of a new password, the one of the password rules.
        /// </summary>
        protected override int MinimumLength => ICredentialManager.MinimumLength;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Password()
        {
        }

        /// <summary>
        /// Processes a password change sent the way earlier releases expected it, with
        /// <c>PUT</c> or <c>PATCH</c>; it is the change <see cref="RestApiPasswordChange.ChangePassword"/>
        /// makes for <c>POST</c>.
        /// </summary>
        /// <param name="request">The request carrying the passwords.</param>
        /// <returns>The response with the <see cref="RestApiPasswordChangeResult"/>.</returns>
        [Method(RequestMethod.PUT)]
        [Method(RequestMethod.PATCH)]
        public IResponse Update(IRequest request)
        {
            return ChangePassword(request);
        }

        /// <summary>
        /// Names the caller's account when its password is this installation's.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The id of the account, or <see langword="null"/> for nobody and for an external account.</returns>
        protected override string GetAccount(IRequest request)
        {
            var account = CurrentAccount(request);

            return account is null || !CoreHub.AuthenticationSourceManager.ManagesPassword(account)
                ? null
                : account.Id.ToString();
        }

        /// <summary>
        /// Checks the current password through the account's source.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="account">The id of the account.</param>
        /// <param name="password">The password entered as the current one.</param>
        /// <returns>True when it is the account's password.</returns>
        protected override bool VerifyPassword(IRequest request, string account, string password)
        {
            var identity = CurrentAccount(request);

            return identity is not null
                && identity.Id.ToString() == account
                && IdentityPassword.IsUsable(identity.PasswordHash)
                && CoreHub.AuthenticationSourceManager.Resolve(identity).VerifyPassword(identity, password ?? string.Empty);
        }

        /// <summary>
        /// Applies the password rules of the installation (length bounds, no password that is
        /// the account's own name).
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="account">The id of the account.</param>
        /// <param name="password">The new password.</param>
        /// <returns>The translated rules it breaks.</returns>
        protected override IEnumerable<string> ValidatePassword(IRequest request, string account, string password)
        {
            return CoreHub.CredentialManager.ValidatePassword(CurrentAccount(request), password)
                .Select(x => I18N.Translate(request, x));
        }

        /// <summary>
        /// Stores the new password and tells the caller so; the toast is shown on the page the
        /// dialog reloads.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <param name="account">The id of the account.</param>
        /// <param name="currentPassword">The confirmed current password.</param>
        /// <param name="newPassword">The new password.</param>
        /// <returns>True when the password was changed.</returns>
        protected override bool StorePassword(IRequest request, string account, string currentPassword, string newPassword)
        {
            if (!Guid.TryParse(account, out var identityId))
            {
                return false;
            }

            // a change made in between (another tab, an administrator) makes the current
            // password wrong again; the manager checks it in the same step as the change
            var required = CoreHub.IdentityManager.GetIdentity(identityId)?.PasswordChangeRequired == true;
            var result = CoreHub.CredentialManager.ChangePassword(identityId, currentPassword, newPassword);

            if (result.Succeeded)
            {
                // the replaced password was known to others - whoever gave it, or read it on the
                // console - so nobody else who signed in with it stays
                if (required)
                {
                    CoreHub.IdentitySessionManager.RevokeOthers(request);
                }

                CoreHub.AddNotification("kleenestar.core:notification.title.updated", "kleenestar.core:profile.security.password.changed");
            }

            return result.Succeeded;
        }

        /// <summary>
        /// Reads the stored account of the caller.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The account, or <see langword="null"/> for nobody.</returns>
        private static Model.Entities.Identity CurrentAccount(IRequest request)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            return identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId);
        }
    }
}
