using KleeneStar.Core.WebAttribute;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebRestApi;

namespace KleeneStar.Core.WWW.Api._1_.Approvals
{
    /// <summary>
    /// REST endpoint recording a decision: <c>POST /api/1/approvals/decide</c> with
    /// <c>{ "approval", "verdict": "approve" | "reject", "reason" }</c>.
    /// </summary>
    /// <remarks>
    /// Only an approver of the step the approval awaits decides, once; a rejection needs a
    /// reason. The decision is recorded with the caller and the time.
    /// </remarks>
    [Title("kleenestar.core:approval.api.decide.title")]
    [Cache]
    [WriteScope(AccessTokenScope.WriteTickets)]
    public sealed class Decide : IRestApi
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public Decide()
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
        /// Handles <c>POST</c>: the decision.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The approval after the decision, or why it was not taken.</returns>
        [Method(RequestMethod.POST)]
        public IResponse Record(IRequest request)
        {
            var payload = JsonApi.Read<ApprovalApi.Payload>(request);
            var approval = ApprovalApi.Resolve(payload, out _);

            if (approval is null)
            {
                return new ResponseNotFound();
            }

            var verdict = payload.Verdict?.Trim().ToLowerInvariant() switch
            {
                "approve" => ApprovalVerdict.Approve,
                "reject" => ApprovalVerdict.Reject,
                _ => (ApprovalVerdict?)null
            };

            if (verdict is null)
            {
                return ApprovalApi.Refuse(request, new ApprovalRefusedException("Choose to approve or to reject."));
            }

            var callerId = CoreHub.SessionManager.GetCurrentIdentityId(request);

            try
            {
                var stored = CoreHub.ApprovalManager.Decide(approval.Id, callerId, verdict.Value, payload.Reason);

                return JsonApi.Json(ApprovalApi.ToDto(stored, callerId, ApprovalApi.Next(stored, request)));
            }
            catch (ApprovalRefusedException refusal)
            {
                return ApprovalApi.Refuse(request, refusal);
            }
        }
    }
}
