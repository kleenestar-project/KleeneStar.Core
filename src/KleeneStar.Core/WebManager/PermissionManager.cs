using KleeneStar.Core.WebPermission;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Manages the grants the permission dialogs administer: which group, account or organization
    /// holds which policy on a resource.
    /// </summary>
    public sealed class PermissionManager : IPermissionManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>
        /// An event that fires when a grant is added.
        /// </summary>
        public event EventHandler<PermissionAssignment> PermissionAssigned;

        /// <summary>
        /// An event that fires when a grant is withdrawn.
        /// </summary>
        public event EventHandler<PermissionAssignment> PermissionRevoked;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The reference to the context of the host.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via Reflection.")]
        private PermissionManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <summary>
        /// Returns the grants on one resource, in the order they are listed.
        /// </summary>
        /// <param name="scope">The kind of resource.</param>
        /// <param name="scopeId">The identifier of the resource within its scope.</param>
        /// <returns>The grants, those of groups first and by name, each holder's by policy.</returns>
        public IEnumerable<PermissionAssignment> GetAssignments(string scope, string scopeId)
        {
            if (string.IsNullOrWhiteSpace(scope) || string.IsNullOrWhiteSpace(scopeId))
            {
                return [];
            }

            var query = new Query<PermissionAssignment>()
                .WhereEqualsIgnoreCase(x => x.Scope, scope);

            // the resource id is compared after materialization so the comparison is the same one
            // the route makes, rather than whatever collation the store happens to use
            return [.. ModelHub.GetPermissionAssignments(query)
                .Where(x => string.Equals(x.ScopeId, scopeId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.GroupId is not null ? 0 : x.OrganizationId is not null ? 1 : 2)
                .ThenBy(x => x.Group?.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x => x.Policy, StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Determines whether an identity holds a permission on a resource.
        /// </summary>
        /// <remarks>
        /// See <see cref="IPermissionManager.IsGranted"/> for the rule an unadministered resource
        /// is answered by. The evaluation is deliberately cheap on the common path: the grants of
        /// the chain are read first, and an empty result ends the check before the identity is
        /// resolved at all.
        /// </remarks>
        /// <param name="identityId">The identity performing the action.</param>
        /// <param name="permission">The permission type required.</param>
        /// <param name="resources">The resource and the resources that contain it, most specific first.</param>
        /// <returns><see langword="true"/> when the action may proceed.</returns>
        public bool IsGranted(Guid identityId, Type permission, params PermissionResource[] resources)
        {
            if (permission is null)
            {
                return true;
            }

            var resolved = (resources ?? [])
                .Where(x => x.IsResolved)
                .ToList();

            if (PermissionImplication.IsContentWrite(permission) && resolved.Any(IsArchivedWorkspace))
            {
                return false;
            }

            var grants = resolved
                .SelectMany(x => GetAssignments(x.Scope, x.ScopeId))
                .ToList();
            var owned = OwnedWorkspacesOf(identityId);
            var owner = owned.Count > 0 && resolved.Any(x =>
                string.Equals(x.Scope, PermissionScope.Workspace, StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(x.ScopeId, out var workspaceId)
                && owned.Contains(workspaceId));
            var ownedInsights = resolved.Any(x => string.Equals(x.Scope, PermissionScope.Insight, StringComparison.OrdinalIgnoreCase))
                ? OwnedInsightsOf(identityId)
                : new HashSet<Guid>();
            var insightOwner = ownedInsights.Count > 0 && resolved.Any(x =>
                string.Equals(x.Scope, PermissionScope.Insight, StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(x.ScopeId, out var insightId)
                && ownedInsights.Contains(insightId));

            return Evaluate(PrincipalsOf(identityId), permission, grants, owner
                ? WorkspacePermissionDefaults.AdminPolicy
                : insightOwner ? InsightPermissionDefaults.AdminPolicy : null);
        }

        /// <summary>
        /// Returns the classes on whose chain an identity does <em>not</em> hold a permission.
        /// </summary>
        /// <remarks>
        /// The set answer of <see cref="IsGranted"/> for every class at once, for a caller that
        /// narrows a query rather than judging one record: the object reads exclude the objects
        /// of these classes. All grants are read in one pass and every class is judged in memory
        /// by the same rule, so the two answers cannot disagree. A class on an unadministered
        /// chain is refused only for an administrative permission, and then only to a caller
        /// outside the installation's administrators.
        /// </remarks>
        /// <param name="identityId">The identity performing the action.</param>
        /// <param name="permission">The permission type required.</param>
        /// <returns>The ids of the refused classes.</returns>
        public IReadOnlySet<Guid> GetRefusedClassIds(Guid identityId, Type permission)
        {
            if (permission is null)
            {
                return new HashSet<Guid>();
            }

            var grants = GetAllAssignments();
            var principals = PrincipalsOf(identityId);
            var owned = OwnedWorkspacesOf(identityId);
            var administrative = PermissionImplication.IsAdministrative(permission);
            var archived = ReadOnlyWorkspacesFor(permission);
            var refused = new HashSet<Guid>();

            // nothing administered or archived anywhere and nothing demanding an administrator:
            // every class is open, and the class table need not be read at all
            if (grants.Count == 0 && archived.Count == 0 && !administrative)
            {
                return refused;
            }

            foreach (var @class in CoreHub.ClassManager.GetClasses(new Query<Class>()))
            {
                if (archived.Contains(@class.WorkspaceId)
                    || !Evaluate(principals, permission, ClassGrants(grants, @class), WorkspaceOwnerPolicy(owned.Contains(@class.WorkspaceId))))
                {
                    refused.Add(@class.Id);
                }
            }

            return refused;
        }

        /// <summary>
        /// Reads the grants once for the class actions rendered in a single response.
        /// </summary>
        /// <param name="identityId">The caller viewing the classes.</param>
        /// <returns>A function that selects the granted permissions for each displayed class.</returns>
        internal static Func<Class, IReadOnlySet<Type>> ClassActions(Guid identityId)
        {
            Type[] permissions =
            [
                typeof(WebPermissions.ClassUpdatePermission),
                typeof(WebPermissions.ClassCopyPermission),
                typeof(WebPermissions.ClassManagePermissionsPermission),
                typeof(WebPermissions.ClassDeletePermission)
            ];
            var grants = GetAllAssignments();
            var principals = PrincipalsOf(identityId);
            var owned = OwnedWorkspacesOf(identityId);

            return item =>
            {
                var chain = ClassGrants(grants, item);
                var owner = WorkspaceOwnerPolicy(owned.Contains(item.WorkspaceId));

                return permissions.Where(permission => Evaluate(principals, permission, chain, owner)).ToHashSet();
            };
        }

        /// <summary>
        /// Combines the grants on a class with the grants inherited from its workspace.
        /// </summary>
        /// <param name="grants">The grants indexed by scope and identifier.</param>
        /// <param name="item">The class being evaluated.</param>
        /// <returns>The assignments on the class and its workspace.</returns>
        private static List<PermissionAssignment> ClassGrants(
            Dictionary<(string Scope, string ScopeId), List<PermissionAssignment>> grants, Class item)
        {
            return Lookup(grants, PermissionScope.Class, item.Id.ToString())
                .Concat(Lookup(grants, PermissionScope.Workspace, item.WorkspaceId.ToString()))
                .ToList();
        }

        /// <summary>
        /// Returns the workspaces on whose chain an identity does <em>not</em> hold a permission,
        /// for a caller that narrows a list of workspaces.
        /// </summary>
        /// <param name="identityId">The identity performing the action.</param>
        /// <param name="permission">The permission type required.</param>
        /// <returns>The ids of the refused workspaces.</returns>
        public IReadOnlySet<Guid> GetRefusedWorkspaceIds(Guid identityId, Type permission)
        {
            if (permission is null)
            {
                return new HashSet<Guid>();
            }

            var grants = GetAllAssignments();
            var principals = PrincipalsOf(identityId);
            var owned = OwnedWorkspacesOf(identityId);
            var refused = ReadOnlyWorkspacesFor(permission);

            // an unadministered workspace refuses only an administrative permission, so the
            // workspace table is read only then; otherwise the administered ones are all there is
            var candidates = PermissionImplication.IsAdministrative(permission)
                ? CoreHub.WorkspaceManager.GetWorkspaces(new Query<Workspace>()).Select(x => x.Id)
                : grants.Keys
                    .Where(x => x.Scope == PermissionScope.Workspace)
                    .Select(x => Guid.TryParse(x.ScopeId, out var id) ? id : Guid.Empty)
                    .Where(x => x != Guid.Empty);

            foreach (var workspaceId in candidates.Distinct())
            {
                if (!Evaluate(principals, permission, [.. Lookup(grants, PermissionScope.Workspace, workspaceId.ToString())], WorkspaceOwnerPolicy(owned.Contains(workspaceId))))
                {
                    refused.Add(workspaceId);
                }
            }

            return refused;
        }

        /// <summary>
        /// Returns the resources of one scope, each its own whole chain (an insight, a
        /// calendar), on which an identity does <em>not</em> hold a non-administrative
        /// permission. Only administered resources can refuse one, so only they are judged.
        /// </summary>
        /// <param name="scope">The kind of resource.</param>
        /// <param name="identityId">The identity performing the action.</param>
        /// <param name="permission">The permission type required.</param>
        /// <returns>The ids of the refused resources.</returns>
        public IReadOnlySet<Guid> GetRefusedIds(string scope, Guid identityId, Type permission)
        {
            var refused = new HashSet<Guid>();

            if (permission is null || string.IsNullOrWhiteSpace(scope))
            {
                return refused;
            }

            var grants = GetAllAssignments();
            var principals = PrincipalsOf(identityId);
            var owned = OwnedResourcesOf(scope, identityId);

            foreach (var (key, chain) in grants.Where(x => x.Key.Scope == scope.ToLowerInvariant()))
            {
                if (Guid.TryParse(key.ScopeId, out var id) && !Evaluate(principals, permission, chain, owned.Contains(id) ? InsightPermissionDefaults.AdminPolicy : null))
                {
                    refused.Add(id);
                }
            }

            return refused;
        }

        /// <summary>
        /// Returns the resources of one scope on which an identity holds a permission through a
        /// grant. A resource without grants is not judged at all - nothing was shared.
        /// </summary>
        /// <param name="scope">The kind of resource.</param>
        /// <param name="identityId">The identity performing the action.</param>
        /// <param name="permission">The permission type required.</param>
        /// <returns>The ids of the granted resources.</returns>
        public IReadOnlySet<Guid> GetGrantedIds(string scope, Guid identityId, Type permission)
        {
            var granted = new HashSet<Guid>();

            if (permission is null || string.IsNullOrWhiteSpace(scope))
            {
                return granted;
            }

            var grants = GetAllAssignments();
            var principals = PrincipalsOf(identityId);
            var owned = OwnedResourcesOf(scope, identityId);

            // every chain read here carries a grant, so Evaluate never takes its reading of an
            // unadministered chain as "open"
            foreach (var (key, chain) in grants.Where(x => x.Key.Scope == scope.ToLowerInvariant()))
            {
                if (Guid.TryParse(key.ScopeId, out var id) && Evaluate(principals, permission, chain, owned.Contains(id) ? InsightPermissionDefaults.AdminPolicy : null))
                {
                    granted.Add(id);
                }
            }

            return granted;
        }

        /// <summary>
        /// Judges a permission against the grants of one chain.
        /// </summary>
        /// <param name="principals">The ids a grant may name to reach the caller (<see cref="PrincipalsOf"/>).</param>
        /// <param name="permission">The permission type required.</param>
        /// <param name="grants">The grants anywhere on the chain.</param>
        /// <param name="ownerPolicy">The administrator policy the caller holds as the owner of the
        /// chain's resource - their personal workspace, or an insight they created - or null when
        /// they own none of it.</param>
        /// <returns><see langword="true"/> when the action may proceed.</returns>
        private static bool Evaluate(IReadOnlySet<Guid> principals, Type permission, IReadOnlyCollection<PermissionAssignment> grants, string ownerPolicy)
        {
            // an owner administers what they own as if granted its administrator policy, whatever
            // the grants say: a grant made or removed by anybody cannot lock them out
            if (ownerPolicy is not null && PermissionImplication.Satisfying(permission).Any(x => Carries(ownerPolicy, x)))
            {
                return true;
            }

            // nothing on the chain was ever administered, so the installation has expressed no
            // restriction on using it - but administering it is still somebody's job, and until a
            // grant names whose, it is the installation's administrators' (fail closed)
            if (grants.Count == 0)
            {
                return !PermissionImplication.IsAdministrative(permission)
                    || principals.Contains(Group.AdministratorsId);
            }

            // everybody the chain was granted to is gone. It stays closed, but somebody has to be
            // able to grant it anew: the installation's administrators stand in for its owner
            if (grants.All(x => x.HolderId == Guid.Empty))
            {
                return principals.Contains(Group.AdministratorsId);
            }

            // one policy can be granted several times over the chain, and resolving what it
            // carries is the expensive half, so each distinct policy is judged once
            var accepted = PermissionImplication.Satisfying(permission).ToList();

            return grants
                .Where(x => principals.Contains(x.HolderId))
                .Select(x => x.Policy)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Any(policy => accepted.Any(x => Carries(policy, x)));
        }

        /// <summary>
        /// Returns the effective groups used for resource permissions, security levels and shared paths.
        /// </summary>
        /// <remarks>
        /// Every caller belongs to the anonymous group. An active account also belongs to the
        /// authenticated group and to each active group named by its stored memberships.
        /// </remarks>
        /// <param name="identityId">The account identifier or <see cref="Guid.Empty"/> for a visitor.</param>
        /// <returns>The effective group identifiers.</returns>
        internal static IReadOnlySet<Guid> GroupsOf(Guid identityId)
        {
            var groups = new HashSet<Guid> { Group.AnonymousId };
            var identity = identityId == Guid.Empty ? null : CoreHub.IdentityManager?.GetIdentity(identityId);

            if (identity?.State != IdentityState.Active)
            {
                return groups;
            }

            groups.Add(Group.AuthenticatedId);

            foreach (var membership in identity.GroupMemberships ?? [])
            {
                if (membership.Group is { State: GroupState.Active } group)
                {
                    groups.Add(group.Id);
                }
            }

            return groups;
        }

        /// <summary>
        /// Returns the ids a grant or a share may name to reach an identity: its effective groups
        /// (<see cref="GroupsOf"/>) and - for an active account - the account itself and the
        /// organizations it belongs to.
        /// </summary>
        /// <remarks>
        /// The answer is shared for the rest of a reading request and follows changes of the
        /// accounts, groups and organizations.
        /// </remarks>
        /// <param name="identityId">The account identifier or <see cref="Guid.Empty"/> for a visitor.</param>
        /// <returns>The identifiers.</returns>
        internal static IReadOnlySet<Guid> PrincipalsOf(Guid identityId)
        {
            return RequestReadCache.Get(
                nameof(PrincipalsOf),
                identityId,
                () =>
                {
                    var principals = GroupsOf(identityId).ToHashSet();

                    // the group of signed-in accounts tells an active account from everybody else
                    if (principals.Contains(Group.AuthenticatedId))
                    {
                        principals.Add(identityId);
                        principals.UnionWith((CoreHub.OrganizationManager?.GetOrganizationsOf(identityId) ?? []).Select(x => x.Id));
                    }

                    return (IReadOnlySet<Guid>)principals;
                },
                typeof(Identity),
                typeof(IdentityGroupMembership),
                typeof(Group),
                typeof(Organization));
        }

        /// <summary>
        /// Determines whether a resource of a chain is an archived workspace.
        /// </summary>
        /// <param name="resource">The resource.</param>
        /// <returns><see langword="true"/> for an archived workspace.</returns>
        private static bool IsArchivedWorkspace(PermissionResource resource)
        {
            return string.Equals(resource.Scope, PermissionScope.Workspace, StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(resource.ScopeId, out var workspaceId)
                && WorkspaceArchive.IsArchived(workspaceId);
        }

        /// <summary>
        /// Returns the workspaces that refuse a permission because they are archived.
        /// </summary>
        /// <param name="permission">The permission.</param>
        /// <returns>The ids; none for a permission that writes no content.</returns>
        private static HashSet<Guid> ReadOnlyWorkspacesFor(Type permission)
        {
            return PermissionImplication.IsContentWrite(permission)
                ? [.. CoreHub.WorkspaceManager.GetWorkspaces(new Query<Workspace>().Where(x => x.State == WorkspaceState.Archived)).Select(x => x.Id)]
                : [];
        }

        /// <summary>
        /// Returns the administrator policy an owner of a personal workspace holds on its chain.
        /// </summary>
        /// <param name="owner">Whether the caller owns the workspace.</param>
        /// <returns>The workspace administrator policy, or null.</returns>
        private static string WorkspaceOwnerPolicy(bool owner)
        {
            return owner ? WorkspacePermissionDefaults.AdminPolicy : null;
        }

        /// <summary>
        /// Returns the resources of a scope that are each their own chain and that an account
        /// owns: the insights it created. Other scopes have no owner.
        /// </summary>
        /// <param name="scope">The kind of resource.</param>
        /// <param name="identityId">The account identifier or <see cref="Guid.Empty"/> for a visitor.</param>
        /// <returns>The identifiers of the owned resources.</returns>
        private static IReadOnlySet<Guid> OwnedResourcesOf(string scope, Guid identityId)
        {
            return string.Equals(scope, PermissionScope.Insight, StringComparison.OrdinalIgnoreCase)
                ? OwnedInsightsOf(identityId)
                : new HashSet<Guid>();
        }

        /// <summary>
        /// Returns the insights an account owns, the ones it created (<see cref="Insight.CreatorId"/>).
        /// </summary>
        /// <remarks>
        /// The creator holds every insight permission on them, whatever the grants say, as the
        /// owner of a personal workspace does on it. Only an active account owns anything, as in
        /// <see cref="OwnedWorkspacesOf"/>. Read from the model directly: the insight reads of
        /// the manager are narrowed by these very permissions.
        /// </remarks>
        /// <param name="identityId">The account identifier or <see cref="Guid.Empty"/> for a visitor.</param>
        /// <returns>The identifiers of the owned insights, empty for a visitor.</returns>
        internal static IReadOnlySet<Guid> OwnedInsightsOf(Guid identityId)
        {
            if (identityId == Guid.Empty)
            {
                return new HashSet<Guid>();
            }

            return RequestReadCache.Get(
                nameof(OwnedInsightsOf),
                identityId,
                () =>
                {
                    if (CoreHub.IdentityManager?.GetIdentity(identityId)?.State != IdentityState.Active)
                    {
                        return (IReadOnlySet<Guid>)new HashSet<Guid>();
                    }

                    return (IReadOnlySet<Guid>)ModelHub
                        .GetInsightSummaries(new Query<Insight>().Where(x => x.CreatorId == identityId))
                        .Select(x => x.Id)
                        .ToHashSet();
                },
                typeof(Insight),
                typeof(Identity));
        }

        /// <summary>
        /// Returns the workspaces an account owns: its personal workspace (<see cref="Workspace.OwnerId"/>)
        /// and the workspaces it created (<see cref="Workspace.CreatorId"/>).
        /// </summary>
        /// <remarks>
        /// Only an active account owns anything here, matching <see cref="GroupsOf"/>: a
        /// deactivated owner loses the rights of the owner with the rights of every group. The
        /// answer is shared for the rest of a reading request and follows workspace changes.
        /// </remarks>
        /// <param name="identityId">The account identifier or <see cref="Guid.Empty"/> for a visitor.</param>
        /// <returns>The identifiers of the owned workspaces, empty for a visitor.</returns>
        internal static IReadOnlySet<Guid> OwnedWorkspacesOf(Guid identityId)
        {
            if (identityId == Guid.Empty || CoreHub.WorkspaceManager is null)
            {
                return new HashSet<Guid>();
            }

            return RequestReadCache.Get(
                nameof(OwnedWorkspacesOf),
                identityId,
                () =>
                {
                    if (CoreHub.IdentityManager?.GetIdentity(identityId)?.State != IdentityState.Active)
                    {
                        return (IReadOnlySet<Guid>)new HashSet<Guid>();
                    }

                    var owned = new HashSet<Guid>();
                    var query = new Query<Workspace>().Where(x => x.OwnerId == identityId || x.CreatorId == identityId);

                    foreach (var workspace in CoreHub.WorkspaceManager.GetWorkspaces(query))
                    {
                        owned.Add(workspace.Id);
                    }

                    return (IReadOnlySet<Guid>)owned;
                },
                typeof(Workspace),
                typeof(Identity));
        }

        /// <summary>
        /// Reads every grant once, keyed by the resource it sits on.
        /// </summary>
        /// <returns>The grants per (scope, resource id), the id compared ignoring case.</returns>
        private static Dictionary<(string Scope, string ScopeId), List<PermissionAssignment>> GetAllAssignments()
        {
            return ModelHub.GetPermissionAssignments(new Query<PermissionAssignment>())
                .Where(x => !string.IsNullOrWhiteSpace(x.Scope) && !string.IsNullOrWhiteSpace(x.ScopeId))
                .GroupBy(x => (x.Scope.ToLowerInvariant(), x.ScopeId.ToLowerInvariant()))
                .ToDictionary(x => x.Key, x => x.ToList());
        }

        /// <summary>
        /// Returns the grants on one resource out of <see cref="GetAllAssignments"/>.
        /// </summary>
        /// <param name="grants">All grants.</param>
        /// <param name="scope">The kind of resource.</param>
        /// <param name="scopeId">The identifier of the resource.</param>
        /// <returns>The grants, empty when there are none.</returns>
        private static IEnumerable<PermissionAssignment> Lookup(Dictionary<(string Scope, string ScopeId), List<PermissionAssignment>> grants, string scope, string scopeId)
        {
            return grants.TryGetValue((scope.ToLowerInvariant(), scopeId.ToLowerInvariant()), out var found) ? found : [];
        }

        /// <summary>
        /// Determines whether a workspace policy grants access to class structure or content.
        /// </summary>
        /// <param name="policy">The registered name of the workspace policy.</param>
        /// <returns>True when the policy carries a permission that reaches the class.</returns>
        internal static bool ReachesClass(string policy)
        {
            return !string.IsNullOrWhiteSpace(policy)
                && (Carries(policy, typeof(WebPermissions.WorkspaceReadContentPermission))
                    || Carries(policy, typeof(WebPermissions.WorkspaceWriteContentPermission))
                    || Carries(policy, typeof(WebPermissions.WorkspaceUpdatePermission)));
        }

        /// <summary>
        /// Remembers which policy carries which permission. The registry of policies does not
        /// change while the host runs, and the question is asked for every grant of every chain.
        /// </summary>
        private static readonly ConcurrentDictionary<(string Policy, Type Permission), bool> _carries = new();

        /// <summary>
        /// Determines whether a granted policy carries a permission.
        /// </summary>
        /// <remarks>
        /// The question is put to the framework registry rather than answered by reading the
        /// attributes here, so a policy the application declares and one a plugin contributes are
        /// judged by the same rule. A grant naming a policy the running system no longer knows
        /// carries nothing, which is the safe reading: it was written against a component that is
        /// gone.
        /// </remarks>
        /// <param name="policy">The registered policy name the grant records.</param>
        /// <param name="permission">The permission type required.</param>
        /// <returns><see langword="true"/> when the policy includes the permission.</returns>
        private static bool Carries(string policy, Type permission)
        {
            var identityManager = CoreHub.ComponentHub?.IdentityManager;

            // without a registry (a fixture wiring none) there is nothing to remember
            if (identityManager is null)
            {
                return false;
            }

            var key = (policy.ToLowerInvariant(), permission);

            if (_carries.TryGetValue(key, out var carries))
            {
                return carries;
            }

            var policyType = PolicyCatalog.GetPolicyType(policy);

            // an unknown policy is not remembered: a registry still filling up (start-up, a
            // fixture) must not fix a "no" that stops being true a moment later
            if (policyType is null)
            {
                return false;
            }

            carries = identityManager.CheckAccess(CoreHub.ApplicationContext, policyType, permission);
            _carries[key] = carries;

            return carries;
        }

        /// <summary>
        /// Grants a group, an account or an organization a policy on a resource.
        /// </summary>
        /// <param name="scope">The kind of resource.</param>
        /// <param name="scopeId">The identifier of the resource within its scope.</param>
        /// <param name="holderId">The group, account or organization the policy is granted to.</param>
        /// <param name="policy">The registered name of the policy.</param>
        /// <returns>The grant, or null when the holder or the policy is not known.</returns>
        public PermissionAssignment Assign(string scope, string scopeId, Guid holderId, string policy)
        {
            if (string.IsNullOrWhiteSpace(scope) || string.IsNullOrWhiteSpace(scopeId))
            {
                return null;
            }

            // a grant naming a policy no guard knows would never take effect, and a grant to a
            // holder that does not exist could never be read back with a name to show
            if (!PolicyCatalog.IsKnown(policy, scope) || GrantHolder.Find(holderId) is not { } holder)
            {
                return null;
            }

            var existing = GetAssignments(scope, scopeId)
                .FirstOrDefault(x => x.HolderId == holderId && string.Equals(x.Policy, policy, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                return existing;
            }

            var assignment = new PermissionAssignment(Guid.NewGuid())
            {
                Scope = scope.ToLowerInvariant(),
                ScopeId = scopeId,
                GroupId = holder.Kind == GrantHolderKind.Group ? holderId : null,
                IdentityId = holder.Kind == GrantHolderKind.Identity ? holderId : null,
                OrganizationId = holder.Kind == GrantHolderKind.Organization ? holderId : null,
                Policy = policy,
                Created = DateTime.UtcNow
            };

            ModelHub.Add(assignment);

            // the reads narrowed by the grants remembered them per request
            ContentVisibility.Invalidate();

            PermissionAssigned?.Invoke(this, assignment);

            // the stored record carries the group, which the caller needs to name it in the list
            return GetAssignments(scope, scopeId)
                .FirstOrDefault(x => x.Id == assignment.Id) ?? assignment;
        }

        /// <summary>
        /// Withdraws a policy from a group, an account or an organization on a resource.
        /// </summary>
        /// <param name="scope">The kind of resource.</param>
        /// <param name="scopeId">The identifier of the resource within its scope.</param>
        /// <param name="holderId">The group, account or organization the policy is withdrawn from.</param>
        /// <param name="policy">The registered name of the policy.</param>
        /// <returns>True when a grant was withdrawn; false when there was none.</returns>
        public bool Revoke(string scope, string scopeId, Guid holderId, string policy)
        {
            // the grants of removed holders all read as held by Guid.Empty, so there can be several
            var assignments = GetAssignments(scope, scopeId)
                .Where(x => x.HolderId == holderId && string.Equals(x.Policy, policy, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (assignments.Count == 0)
            {
                return false;
            }

            assignments.ForEach(ModelHub.Remove);

            // the reads narrowed by the grants remembered them per request
            ContentVisibility.Invalidate();

            foreach (var assignment in assignments)
            {
                PermissionRevoked?.Invoke(this, assignment);
            }

            return true;
        }

        /// <summary>
        /// Release of unmanaged resources reserved during use.
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
