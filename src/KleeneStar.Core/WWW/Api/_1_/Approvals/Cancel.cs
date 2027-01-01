using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Approvals
{
    /// <summary>
    /// REST endpoint withdrawing a pending approval: <c>POST /api/1/approvals/cancel</c> with
    /// <c>{ "approval" }</c> - by its requester, or by an administrator of the object's workspace.
    /// </summary>
    [Title("kleenestar.core:approval.api.cancel.title")]
    [Cache]
    [WriteScope(Model.Entities.AccessTokenScope.WriteTickets)]
    public sealed class Cancel : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Cancel()
        {
        }

        /// <summary>
        /// Handles <c>GET</c>: the load of the form, which has no values of its own.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The empty form.</returns>
        [Method(RequestMethod.GET)]
        public IResponse Load(IRequest request)
        {
            return JsonApi.EmptyForm();
        }

        /// <summary>
        /// Handles <c>POST</c>: withdraws the approval.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The approval, or why it cannot be withdrawn.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Withdraw(IRequest request)
        {
            var payload = JsonApi.Read<ApprovalApi.Payload>(request);
            var approval = ApprovalApi.Resolve(payload, out var @object);

            if (approval is null)
            {
                return new ResponseNotFound();
            }

            var callerId = CoreHub.SessionManager.GetCurrentIdentityId(request);
            var administrator = ContentAuthorization.MayAdministerWorkspace(@object.WorkspaceId, request);

            try
            {
                var stored = CoreHub.ApprovalManager.Cancel(approval.Id, callerId, administrator);

                return JsonApi.Json(ApprovalApi.ToDto(stored, callerId, ApprovalApi.Next(stored, request)));
            }
            catch (ApprovalRefusedException refusal)
            {
                return ApprovalApi.Refuse(request, refusal);
            }
        }
    }
}
