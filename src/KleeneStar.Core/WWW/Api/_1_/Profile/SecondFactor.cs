using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using System;
using System.Text.Json;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Profile
{
    /// <summary>
    /// The second factor of the signed-in account: <c>POST</c> begins a setup, <c>PUT</c>
    /// confirms it with a code, <c>PATCH</c> renews the recovery codes, <c>DELETE</c> removes it.
    /// </summary>
    /// <remarks>
    /// Every verb that starts something is confirmed first
    /// (<see cref="ManageSecondFactorAction"/>): with the password, or with a code once the
    /// account has a second factor. The confirmation of a setup is the code itself. A personal
    /// access token manages no second factor, because it is what the second factor guards.
    /// </remarks>
    [Title("Second factor")]
    [Cache]
    public sealed class SecondFactor : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public SecondFactor()
        {
        }

        /// <summary>
        /// Begins a setup and answers what the authenticator app needs.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The secret and the address of the QR code.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Begin(IRequest request)
        {
            if (Refuse(request, out var identityId) is { } refusal)
            {
                return refusal;
            }

            CoreHub.ComponentHub.ElevationManager.Demand<ManageSecondFactorAction>(request, I18N.Translate(request, "kleenestar.core:secondfactor.subject.setup"));

            try
            {
                var setup = CoreHub.SecondFactorManager.Begin(identityId);

                return JsonApi.Json(new { setup.Secret, setup.Uri, Setup = setup.Id });
            }
            catch (InvalidOperationException ex)
            {
                // the installation has no usable key to encrypt the secret with
                CoreHub.ComponentHub?.LogManager?.DefaultLog?.Exception(ex);

                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:secondfactor.unavailable"));
            }
        }

        /// <summary>
        /// Confirms a setup with the code of the authenticator app.
        /// </summary>
        /// <param name="request">The current HTTP request, with <c>setup</c> and <c>code</c> in its body.</param>
        /// <returns>The recovery codes; 409 when the setup is not the one that waits to be
        /// confirmed, so the caller has to begin again.</returns>
        [Method(RequestMethod.PUT)]
        public IResponse Confirm(IRequest request)
        {
            if (Refuse(request, out var identityId) is { } refusal)
            {
                return refusal;
            }

            var payload = JsonApi.Read<CodePayload>(request);

            return Answer(request, CoreHub.SecondFactorManager.Confirm(identityId, payload?.Setup, payload?.Code));
        }

        /// <summary>
        /// Issues new recovery codes.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The recovery codes.</returns>
        [Method(RequestMethod.PATCH)]
        public IResponse Renew(IRequest request)
        {
            if (Refuse(request, out var identityId) is { } refusal)
            {
                return refusal;
            }

            CoreHub.ComponentHub.ElevationManager.Demand<ManageSecondFactorAction>(request, I18N.Translate(request, "kleenestar.core:secondfactor.subject.codes"));

            return Answer(request, CoreHub.SecondFactorManager.RenewRecoveryCodes(identityId));
        }

        /// <summary>
        /// Removes the second factor.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>An empty answer, or why it stays.</returns>
        [Method(RequestMethod.DELETE)]
        public IResponse Remove(IRequest request)
        {
            if (Refuse(request, out var identityId) is { } refusal)
            {
                return refusal;
            }

            // refused before anything is confirmed: a code should not be spent on a no
            if (CoreHub.SecondFactorManager.IsRequired())
            {
                return Answer(request, new SecondFactorResult(SecondFactorOutcome.Required));
            }

            CoreHub.ComponentHub.ElevationManager.Demand<ManageSecondFactorAction>(request, I18N.Translate(request, "kleenestar.core:secondfactor.subject.remove"));

            return Answer(request, CoreHub.SecondFactorManager.Remove(identityId));
        }

        /// <summary>
        /// Refuses a caller who can have no second factor here.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <param name="identityId">The signed-in account.</param>
        /// <returns>The refusal, or <see langword="null"/>.</returns>
        private static IResponse Refuse(IRequest request, out Guid identityId)
        {
            identityId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            if (identityId == Guid.Empty || CoreHub.SessionManager.GetCurrentCredential(request)?.Personal == true)
            {
                return new ResponseForbidden();
            }

            return CoreHub.SecondFactorManager.Applies(CoreHub.IdentityManager.GetIdentity(identityId))
                ? null
                : Answer(request, new SecondFactorResult(SecondFactorOutcome.NotApplicable));
        }

        /// <summary>
        /// Answers the outcome of an operation.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <param name="result">The result.</param>
        /// <returns>The recovery codes it issued, or the reason of the refusal.</returns>
        private static IResponse Answer(IRequest request, SecondFactorResult result)
        {
            if (result.Succeeded)
            {
                return JsonApi.Json(new { RecoveryCodes = result.RecoveryCodes ?? [] });
            }

            var refusal = SecondFactorAnswer.Describe(request, result);

            return result.Outcome == SecondFactorOutcome.Superseded
                ? new ResponseConflict { Content = JsonSerializer.SerializeToUtf8Bytes(new { message = refusal }) }.AddHeaderContentType("application/json")
                : JsonApi.Refuse(refusal);
        }

        /// <summary>
        /// The body that confirms a setup.
        /// </summary>
        private sealed class CodePayload
        {
            /// <summary>
            /// Gets or sets the setup the code belongs to.
            /// </summary>
            public string Setup { get; set; }

            /// <summary>
            /// Gets or sets the code of the authenticator app.
            /// </summary>
            public string Code { get; set; }
        }
    }
}
