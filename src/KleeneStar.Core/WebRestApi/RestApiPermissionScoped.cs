using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebAttribute;
using WebExpress.WebCore.WebMessage;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Serves the permission dialog of one kind of resource: the grants on it, and the additions
    /// and withdrawals the dialog performs.
    /// </summary>
    /// <remarks>
    /// Every resource administers the same thing — which group, organization or account holds
    /// which policy on it (the framework calls each of them a group) — so the
    /// work is done once here and a resource contributes only its scope and how its id is read
    /// from the route.
    ///
    /// The store stays pair-based: a single grant is added and withdrawn here, while the dialog
    /// edits a group's whole policy set at once. Turning that set into the pairs to add and the
    /// pairs to withdraw is the base endpoint's job, so nothing of it appears in this class.
    /// </remarks>
    public abstract class RestApiPermissionScoped : RestApiPermission
    {
        /// <summary>
        /// Gets the kind of resource this endpoint administers, as named in
        /// <see cref="PermissionScope"/>.
        /// </summary>
        protected abstract string Scope { get; }

        /// <summary>
        /// Returns the identifier of the resource the request addresses.
        /// </summary>
        /// <param name="request">The request whose route names the resource.</param>
        /// <returns>The identifier, or null when the route addresses none.</returns>
        protected abstract string ResolveScopeId(IRequest request);

        /// <summary>
        /// Gets the policy the owner of a resource holds on it whatever its grants say - its
        /// administrator policy - or null for a kind of resource that has no owner.
        /// </summary>
        protected virtual string OwnerPolicy => null;

        /// <summary>
        /// Returns the account that owns the resource the request addresses: the one that holds
        /// <see cref="OwnerPolicy"/> on it without a grant.
        /// </summary>
        /// <param name="request">The request whose route names the resource.</param>
        /// <returns>The owner's account id, or null when the resource has no owner.</returns>
        protected virtual Guid? ResolveOwner(IRequest request)
        {
            return null;
        }

        /// <summary>
        /// Determines whether the caller may read and change the grants the request addresses.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>True when the caller can administer the addressed resource.</returns>
        protected virtual bool Authorized(IRequest request)
        {
            return false;
        }

        /// <summary>
        /// Uses the resource administrator's permission for all WebExpress assignment writes.
        /// </summary>
        /// <remarks>
        /// WebExpress calls this method before creating, replacing or revoking assignments.
        /// Each resource defines the same authorization rule for its dialog and its writes.
        /// </remarks>
        /// <param name="request">The request identifying the resource and the caller.</param>
        /// <returns>True when the resource exists and the caller may administer its grants.</returns>
        protected sealed override bool CanManage(IRequest request)
        {
            return Authorized(request) && !string.IsNullOrWhiteSpace(ResolveScopeId(request));
        }

        /// <summary>
        /// Answers the grants, once the caller may administer them.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <returns>The HTTP response.</returns>
        [Method(RequestMethod.GET)]
        public override IResponse Retrieve(IRequest request)
        {
            return Authorized(request) ? base.Retrieve(request) : new ResponseForbidden();
        }

        /// <summary>
        /// Returns the grants on the addressed resource.
        /// </summary>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>
        /// The grants, naming the holder and the policy. Empty when the route addresses no resource.
        /// </returns>
        protected override IEnumerable<RestApiPermissionItem> RetrieveAssignments(IRequest request)
        {
            var scopeId = ResolveScopeId(request);
            var owner = OwnerPolicy is null ? null : OwnerItem(request);

            // the owner's rights are the resource's own, not a grant: the dialog shows them as
            // its first row, locked - neither changed nor revoked
            if (owner is not null)
            {
                yield return owner;
            }

            foreach (var assignment in CoreHub.PermissionManager.GetAssignments(Scope, scopeId))
            {
                yield return ItemOf(assignment, request);
            }
        }

        /// <summary>
        /// Describes a grant for the dialog, with the name and the icon or picture of its holder.
        /// </summary>
        /// <param name="assignment">The grant.</param>
        /// <param name="request">The request providing the display language.</param>
        /// <returns>The item.</returns>
        private RestApiPermissionItem ItemOf(PermissionAssignment assignment, IRequest request)
        {
            var holder = GrantHolderDirectory.Find(assignment.HolderId);

            return new RestApiPermissionItem()
            {
                GroupId = assignment.HolderId.ToString(),
                GroupName = holder?.Holder.Name ?? I18N.Translate(request, "kleenestar.core:permission.holder.removed"),
                Icon = holder?.Icon,
                Image = holder?.Image,
                PolicyId = assignment.Policy,
                PolicyName = PolicyCatalog.GetLabel(assignment.Policy, Scope)
            };
        }

        /// <summary>
        /// Builds the locked row of the owner of the resource the request addresses.
        /// </summary>
        /// <remarks>
        /// The row is keyed by the owner's account id. A grant naming the owner's account merges
        /// into it, which loses nothing: the owner holds the administrator policy already.
        /// An inactive owner holds nothing (<c>PermissionManager</c>) and
        /// gets no row.
        /// </remarks>
        /// <param name="request">The request whose route names the resource.</param>
        /// <returns>The owner's row, or null when the resource has no active owner.</returns>
        private RestApiPermissionItem OwnerItem(IRequest request)
        {
            if (ResolveOwner(request) is not { } ownerId || ownerId == Guid.Empty)
            {
                return null;
            }

            var identity = CoreHub.IdentityManager.GetIdentity(ownerId);

            if (identity is null || identity.State != IdentityState.Active)
            {
                return null;
            }

            return new RestApiPermissionItem()
            {
                GroupId = ownerId.ToString(),
                GroupName = GrantHolder.NameOf(identity),
                Image = GrantHolderDirectory.Picture(identity),
                Badge = I18N.Translate(request, "kleenestar.core:permission.owner"),
                PolicyId = OwnerPolicy,
                PolicyName = PolicyCatalog.GetLabel(OwnerPolicy, Scope),
                Locked = true
            };
        }

        /// <summary>
        /// Grants a group, an organization or an account a policy on the addressed resource.
        /// </summary>
        /// <param name="groupId">The id of the holder the policy is granted to.</param>
        /// <param name="policyId">The registered name of the policy.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>
        /// The grant, or null when the resource, the holder or the policy is not known — rather than
        /// storing a grant that cannot take effect. A row whose every policy is refused this way
        /// and that holds nothing already is reported as not found by the base endpoint.
        /// </returns>
        protected override RestApiPermissionItem AddAssignment(string groupId, string policyId, IRequest request)
        {
            var scopeId = ResolveScopeId(request);

            if (!Guid.TryParse(groupId, out var holderId))
            {
                return null;
            }

            var assignment = CoreHub.PermissionManager.Assign(Scope, scopeId, holderId, policyId);

            return assignment is null ? null : ItemOf(assignment, request);
        }

        /// <summary>
        /// Withdraws a policy from a group, an organization or an account on the addressed resource.
        /// </summary>
        /// <param name="groupId">The id of the holder the policy is withdrawn from.</param>
        /// <param name="policyId">The registered name of the policy.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>True when a grant was withdrawn; false when there was none.</returns>
        protected override bool RemoveAssignment(string groupId, string policyId, IRequest request)
        {
            var scopeId = ResolveScopeId(request);

            return Guid.TryParse(groupId, out var holderId) &&
                CoreHub.PermissionManager.Revoke(Scope, scopeId, holderId, policyId);
        }

        /// <summary>
        /// Narrows the listed rows by the dialog's search term.
        /// </summary>
        /// <remarks>
        /// A row is a holder with every policy it holds, so the term is matched against what that
        /// row shows — the name and the chips as labelled — and searching for what is on screen
        /// finds it. The registered policy name is matched as well, because it is what the grant is
        /// stored under and what an administrator is likely to have at hand.
        /// </remarks>
        /// <param name="search">The search term.</param>
        /// <param name="entries">The rows to narrow.</param>
        /// <param name="request">The request that provides the operational context.</param>
        /// <returns>The matching rows.</returns>
        protected override IEnumerable<RestApiPermissionEntry> Filter(string search, IEnumerable<RestApiPermissionEntry> entries, IRequest request)
        {
            if (string.IsNullOrWhiteSpace(search) || search == "null")
            {
                return entries;
            }

            return entries.Where(x =>
                (x.GroupName ?? string.Empty).Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (x.PolicyIds ?? []).Any(policy =>
                    (policy ?? string.Empty).Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    (PolicyCatalog.GetLabel(policy, Scope) ?? string.Empty).Contains(search, StringComparison.OrdinalIgnoreCase)));
        }
    }
}
