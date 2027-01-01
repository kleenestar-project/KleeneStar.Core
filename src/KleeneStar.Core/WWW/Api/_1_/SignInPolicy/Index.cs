using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model;
using System.Collections.Generic;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;
using WebExpress.WebCore.WebSettingPage;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WWW.Api._1_.SignInPolicy
{
    /// <summary>
    /// What the installation demands of a sign-in. There is one record, it is read and changed
    /// by administrators only, and it can be neither created nor deleted.
    /// </summary>
    [Title("kleenestar.core:setting.signin.title")]
    [Cache]
    public sealed class Index : RestApiCrud<Model.Entities.SignInPolicy>
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Index()
        {
        }

        /// <summary>
        /// Refuses a creation: the policy is one record.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The refusal.</returns>
        [Method(RequestMethod.POST)]
        public override IResponse Create(IRequest request)
        {
            return new ResponseForbidden();
        }

        /// <summary>
        /// Answers the policy to an administrator.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.GET)]
        public override IResponse Retrieve(IRequest request)
        {
            return AccountAuthorization.IsAdministrator(request)
                ? base.Retrieve(request)
                : new ResponseForbidden();
        }

        /// <summary>
        /// Changes the policy on behalf of an administrator who confirmed it.
        /// </summary>
        /// <remarks>
        /// A personal access token does not reach the policy: a stolen one would otherwise lift
        /// the second factor of the whole installation. A sign-in confirms the change like the
        /// page of the settings itself, so a form on an open page asks nothing twice.
        /// </remarks>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The response.</returns>
        [Method(RequestMethod.PUT)]
        [Method(RequestMethod.PATCH)]
        public override IResponse Update(IRequest request)
        {
            if (!AccountAuthorization.IsAdministrator(request) || CoreHub.SessionManager.GetCurrentCredential(request)?.Personal == true)
            {
                return new ResponseForbidden();
            }

            CoreHub.ComponentHub.ElevationManager.Demand<ManageSettingsAction>(request);

            return base.Update(request);
        }

        /// <summary>
        /// Refuses a deletion: the policy is one record.
        /// </summary>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The refusal.</returns>
        [Method(RequestMethod.DELETE)]
        public override IResponse Delete(IRequest request)
        {
            return new ResponseForbidden();
        }

        /// <summary>
        /// Creates a new instance of an <see cref="IQueryContext"/> for executing queries.
        /// </summary>
        /// <returns>The context.</returns>
        protected override IQueryContext CreateContext()
        {
            return ModelHub.CreateDbContext();
        }

        /// <summary>
        /// Returns the policy, whatever the query asks for: a fresh installation has no row yet
        /// and demands nothing.
        /// </summary>
        /// <param name="query">The query parameters.</param>
        /// <param name="context">The execution context.</param>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The one record.</returns>
        protected override IEnumerable<Model.Entities.SignInPolicy> Retrieve(IQuery<Model.Entities.SignInPolicy> query, IQueryContext context, IRequest request)
        {
            return [new Model.Entities.SignInPolicy { SecondFactorRequired = CoreHub.SecondFactorManager.IsRequired() }];
        }

        /// <summary>
        /// Refuses to demand a second factor from everybody while the administrator deciding it
        /// has none.
        /// </summary>
        /// <param name="existingItem">The policy.</param>
        /// <param name="payload">The submitted fields.</param>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The validation result.</returns>
        protected override IRestApiValidationResult Validate(Model.Entities.SignInPolicy existingItem, RestApiCrudFormData payload, IRequest request)
        {
            var result = base.Validate(existingItem, payload, request);
            var field = payload.TryRead<bool>(nameof(Model.Entities.SignInPolicy.SecondFactorRequired));

            if (field.State == RestApiFormFieldState.Valid && field.Value && !CoreHub.SecondFactorManager.IsRequired())
            {
                var actorId = CoreHub.SessionManager.GetCurrentIdentityId(request);

                if (CoreHub.SecondFactorManager.Applies(CoreHub.IdentityManager.GetIdentity(actorId)) && !CoreHub.SecondFactorManager.IsActive(actorId))
                {
                    result.Add(I18N.Translate(request, "kleenestar.core:setting.signin.secondfactor.own"), nameof(Model.Entities.SignInPolicy.SecondFactorRequired));
                }
            }

            return result;
        }

        /// <summary>
        /// Stores the policy through the manager, which ends the sessions it no longer permits.
        /// </summary>
        /// <param name="existingItem">The policy.</param>
        /// <param name="payload">The submitted fields.</param>
        /// <param name="request">The current HTTP request.</param>
        /// <returns>The result.</returns>
        protected override IRestApiCrudResultUpdate Update(Model.Entities.SignInPolicy existingItem, RestApiCrudFormData payload, IRequest request)
        {
            var res = base.Update(existingItem, payload, request);
            var stored = CoreHub.SecondFactorManager.SetRequired(existingItem.SecondFactorRequired, CoreHub.SessionManager.GetCurrentIdentityId(request));

            if (stored.Outcome == SecondFactorOutcome.NotSetUp)
            {
                throw new RestApiRefusal("kleenestar.core:setting.signin.secondfactor.own");
            }

            return res;
        }
    }
}
