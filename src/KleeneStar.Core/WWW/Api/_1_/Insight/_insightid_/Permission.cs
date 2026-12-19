using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebRestApi;
using System;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WWW.Api._1_.Insight._insightid_
{
    /// <summary>
    /// Serves the permission dialog of an insight: which group holds which policy on it.
    /// </summary>
    [IncludeSubPaths]
    [Cache]
    public sealed class Permission : RestApiPermissionScoped
    {
        /// <summary>
        /// Gets the kind of resource this endpoint administers.
        /// </summary>
        protected override string Scope => PermissionScope.Insight;

        /// <summary>
        /// Determines whether the caller may administer who may do what with the insight.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns><see langword="true"/> when the request may proceed.</returns>
        protected override bool Authorized(IRequest request)
        {
            var id = request?.GetParameter<InsightIdParameter>()?.Value;

            return ContentAuthorization.MayUseInsight(
                Guid.TryParse(id, out var insightId) ? insightId : null,
                request,
                typeof(WebPermissions.InsightManageProfilesPermission));
        }

        /// <summary>
        /// Returns the insight the request addresses.
        /// </summary>
        /// <param name="request">The request whose route names the insight.</param>
        /// <returns>The insight id, or null when the route addresses none.</returns>
        protected override string ResolveScopeId(IRequest request)
        {
            var id = request?.GetParameter<InsightIdParameter>()?.Value;

            return Guid.TryParse(id, out var insightId)
                ? CoreHub.InsightManager.GetInsight(insightId)?.Id.ToString()
                : null;
        }

        /// <summary>
        /// Gets the policy the owner holds on the insight whatever its grants say.
        /// </summary>
        protected override string OwnerPolicy => "insight_admin_policy";

        /// <summary>
        /// Returns the owner of the insight: the account that created it.
        /// </summary>
        /// <param name="request">The request whose route names the insight.</param>
        /// <returns>The owner's account id, or null when nobody recorded creating it.</returns>
        protected override Guid? ResolveOwner(IRequest request)
        {
            var id = request?.GetParameter<InsightIdParameter>()?.Value;

            return Guid.TryParse(id, out var insightId)
                ? CoreHub.InsightManager.GetInsight(insightId)?.CreatorId
                : null;
        }

        /// <summary>
        /// Grants a policy to a group on the insight. The first grant of an insight brings the
        /// defaults along (<see cref="InsightPermissionDefaults"/>), except for the group it
        /// names, so making the insight administered takes nobody's access away.
        /// </summary>
        /// <param name="groupId">The group to grant the policy to.</param>
        /// <param name="policyId">The policy to grant.</param>
        /// <param name="request">The request naming the insight.</param>
        /// <returns>The grant, or null when it was refused.</returns>
        protected override RestApiPermissionItem AddAssignment(string groupId, string policyId, IRequest request)
        {
            var scopeId = ResolveScopeId(request);

            if (!string.IsNullOrWhiteSpace(scopeId)
                && Guid.TryParse(groupId, out var group)
                && !CoreHub.PermissionManager.GetAssignments(Scope, scopeId).Any())
            {
                foreach (var (defaultGroup, policy) in InsightPermissionDefaults.Grants.Where(x => x.GroupId != group))
                {
                    CoreHub.PermissionManager.Assign(Scope, scopeId, defaultGroup, policy);
                }
            }

            return base.AddAssignment(groupId, policyId, request);
        }
    }
}
