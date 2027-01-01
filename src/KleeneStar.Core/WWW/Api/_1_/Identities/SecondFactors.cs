using KleeneStar.Core.WebIdentity;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using WebExpress.WebApp.WebMessageQueue;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Identities
{
    /// <summary>
    /// Removes the second factor of an account whose owner lost it. Administrators only; the
    /// step is confirmed (<see cref="ResetSecondFactorAction"/>) and ends the account's sessions.
    /// </summary>
    /// <remarks>
    /// An administrator's own second factor is not reset here: the profile removes it, against a
    /// code. Otherwise an unattended administrator's browser would shed it with a click.
    /// </remarks>
    [Title("Second factors")]
    [Cache]
    public sealed class SecondFactors : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public SecondFactors()
        {
        }

        /// <summary>
        /// Answers the load of the dialog, which has no values of its own.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>An empty form.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Retrieve(IRequest request)
        {
            return AccountAuthorization.IsAdministrator(request) ? JsonApi.EmptyForm() : new ResponseForbidden();
        }

        /// <summary>
        /// Removes the second factor of an account.
        /// </summary>
        /// <param name="request">The current HTTP request, with <c>identityId</c> in its body.</param>
        /// <returns>What was done, or why not.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Reset(IRequest request)
        {
            if (!AccountAuthorization.IsAdministrator(request) || CoreHub.SessionManager.GetCurrentCredential(request)?.Personal == true)
            {
                return new ResponseForbidden();
            }

            var identityId = JsonApi.ParseId(JsonApi.Read<ResetPayload>(request)?.IdentityId) ?? Guid.Empty;
            var account = identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId);

            if (account is null || !CoreHub.SecondFactorManager.IsActive(identityId))
            {
                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:setting.identity.secondfactor.none"));
            }

            if (identityId == CoreHub.SessionManager.GetCurrentIdentityId(request))
            {
                return JsonApi.Refuse(I18N.Translate(request, "kleenestar.core:setting.identity.secondfactor.own"));
            }

            CoreHub.ComponentHub.ElevationManager.Demand<ResetSecondFactorAction>(request, account.UserName ?? account.Name);

            var result = CoreHub.SecondFactorManager.Reset(identityId);

            if (!result.Succeeded)
            {
                return JsonApi.Refuse(SecondFactorAnswer.Describe(request, result));
            }

            // the table of the accounts shows who has a second factor
            _ = DataChangedNotifier.NotifyAsync<Identity>(DataChangeOperation.Updated, identityId.ToString());

            return JsonApi.Json(new
            {
                message = I18N.Translate(request, CoreHub.SecondFactorManager.IsRequired()
                    ? "kleenestar.core:setting.identity.secondfactor.done.required"
                    : "kleenestar.core:setting.identity.secondfactor.done")
            });
        }

        /// <summary>
        /// The body of the request.
        /// </summary>
        private sealed class ResetPayload
        {
            /// <summary>
            /// Gets or sets the account.
            /// </summary>
            public string IdentityId { get; set; }
        }
    }
}
