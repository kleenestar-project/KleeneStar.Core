using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using WebExpress.WebCore;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebPermission
{
    /// <summary>
    /// Narrows the reads of objects and workspaces to what the caller's grants let them read.
    /// </summary>
    /// <remarks>
    /// The permission counterpart of the security-level filter, and enforced the same way: once,
    /// as a <em>predicate on the query</em> of the manager every read passes through
    /// (<c>ObjectManager</c>), so it lands before paging and guards a list written tomorrow
    /// without its author knowing. An object is readable when its class's chain grants
    /// <see cref="ObjectReadPermission"/> (a workspace grant reaches it through
    /// <see cref="PermissionImplication"/>); a workspace appears in a list when its chain grants
    /// <see cref="WorkspaceReadPermission"/>.
    /// <para>
    /// <b>Nobody acting is the system acting.</b> Without a request and without a
    /// <c>BeginIdentity</c> scope (<c>ISessionManager.HasCaller</c>) nothing is narrowed: the
    /// start-up, the seeder and background work read what exists. A read made on the system's
    /// behalf <em>inside</em> a request lifts both filters with the one scope that already
    /// exists for it, <c>ISecurityLevelManager.BeginUnrestricted</c>.
    /// </para>
    /// <para>
    /// Each request reuses the refused sets while the grants, group memberships and resource
    /// chains that determine visibility remain unchanged.
    /// </para>
    /// </remarks>
    public static class ContentVisibility
    {
        /// <summary>
        /// Bumped on every change of a grant, which invalidates what requests remembered.
        /// </summary>
        private static int _version;

        /// <summary>
        /// Narrows an object query to the objects the caller may read.
        /// </summary>
        /// <param name="query">The query to narrow.</param>
        /// <returns>The narrowed query, or the query itself when nothing narrows.</returns>
        public static IQuery<ObjectEntity> Restrict(IQuery<ObjectEntity> query)
        {
            if (query is null || !Applies())
            {
                return query;
            }

            var refused = Refused(Kind.Class, typeof(ObjectReadPermission));

            if (refused.Count == 0)
            {
                return query;
            }

            var ids = refused.ToList();

            return query.Where(x => !ids.Contains(x.ClassId));
        }

        /// <summary>
        /// Narrows a workspace query to the workspaces the caller may read.
        /// </summary>
        /// <param name="query">The query to narrow.</param>
        /// <returns>The narrowed query, or the query itself when nothing narrows.</returns>
        public static IQuery<Workspace> Restrict(IQuery<Workspace> query)
        {
            if (query is null || !Applies())
            {
                return query;
            }

            var refused = Refused(Kind.Workspace, typeof(WorkspaceReadPermission));

            if (refused.Count == 0)
            {
                return query;
            }

            var ids = refused.ToList();

            return query.Where(x => !ids.Contains(x.Id));
        }

        /// <summary>
        /// Determines whether the caller may read a workspace - the single-record answer of
        /// <see cref="Restrict(IQuery{Workspace})"/>, for a list that is already materialized.
        /// </summary>
        /// <param name="workspaceId">The workspace.</param>
        /// <returns><see langword="true"/> when the workspace may be shown.</returns>
        public static bool MayRead(Guid workspaceId)
        {
            return !Applies() || !Refused(Kind.Workspace, typeof(WorkspaceReadPermission)).Contains(workspaceId);
        }

        /// <summary>
        /// Determines whether the caller may read at least one workspace - whether a list of
        /// workspaces, and the menu leading to it, has anything to show them.
        /// </summary>
        /// <returns><see langword="true"/> when one workspace or more is readable.</returns>
        public static bool MayReadAnyWorkspace()
        {
            return CoreHub.WorkspaceManager
                .GetWorkspaces(Restrict(new Query<Workspace>().WithPaging(0, 1)))
                .Any();
        }

        /// <summary>
        /// Determines whether the caller may read the objects of at least one class of a kind -
        /// whether the kind's header menu has anything for them.
        /// </summary>
        /// <param name="kind">The object kind (issue, document, blog, asset, ...).</param>
        /// <returns><see langword="true"/> when a class of the kind is readable.</returns>
        public static bool MayReadAnyOfKind(string kind)
        {
            var normalized = ObjectKind.Normalize(kind);
            var classes = CoreHub.ClassManager
                .GetClasses(new Query<Class>())
                .Where(x => string.Equals(ObjectKind.Normalize(x.Kind), normalized, StringComparison.OrdinalIgnoreCase));

            if (!Applies())
            {
                return classes.Any();
            }

            var refused = Refused(Kind.Class, typeof(ObjectReadPermission));

            return classes.Any(x => !refused.Contains(x.Id));
        }

        /// <summary>
        /// Determines whether the caller may read the objects of a class - the single-record
        /// answer of <see cref="Restrict(IQuery{ObjectEntity})"/>, for a list of classes that
        /// leads to their objects.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <returns><see langword="true"/> when the objects of the class may be shown.</returns>
        public static bool MayReadObjectsOf(Guid classId)
        {
            return !Applies() || !Refused(Kind.Class, typeof(ObjectReadPermission)).Contains(classId);
        }

        /// <summary>
        /// Narrows an insight query to the insights the caller may read.
        /// </summary>
        /// <remarks>
        /// An insight belongs to no workspace, so the workspace grants that keep an anonymous
        /// visitor out say nothing about it. Insights are therefore for signed-in callers: an
        /// anonymous one reads none. A signed-in caller reads every insight whose own grants
        /// (the insight's permission dialog) do not refuse <see cref="InsightReadPermission"/>.
        /// </remarks>
        /// <param name="query">The query to narrow.</param>
        /// <returns>The narrowed query.</returns>
        public static IQuery<Insight> Restrict(IQuery<Insight> query)
        {
            if (query is null || !Applies())
            {
                return query;
            }

            if (CoreHub.SessionManager.GetCurrentIdentityId(null) == Guid.Empty)
            {
                return query.Where(x => false);
            }

            var refused = Refused(Kind.Insight, typeof(InsightReadPermission));

            if (refused.Count == 0)
            {
                return query;
            }

            var ids = refused.ToList();

            return query.Where(x => !ids.Contains(x.Id));
        }

        /// <summary>
        /// Determines whether the caller may read at least one insight, or create one - whether
        /// the insights menu has anything for them. Both need a signed-in caller.
        /// </summary>
        /// <returns><see langword="true"/> when the insights menu is offered.</returns>
        public static bool MayUseInsights()
        {
            return !Applies() || CoreHub.SessionManager.GetCurrentIdentityId(null) != Guid.Empty;
        }

        /// <summary>
        /// Returns the classes whose objects' history the caller may not read, so a search for
        /// former values leaves them out.
        /// </summary>
        /// <returns>The ids of the classes; empty when nothing narrows.</returns>
        public static IReadOnlySet<Guid> ClassesWithoutHistory()
        {
            return Applies() ? Refused(Kind.Class, typeof(ObjectReadHistoryPermission)) : new HashSet<Guid>();
        }

        /// <summary>
        /// Returns the classes whose field values the caller may not read, so a list or a search
        /// that reads fields gives none of them away.
        /// </summary>
        /// <returns>The ids of the classes; empty when nothing narrows.</returns>
        public static IReadOnlySet<Guid> ClassesWithoutFieldValues()
        {
            return Applies() ? Refused(Kind.Class, typeof(FieldReadValuesPermission)) : new HashSet<Guid>();
        }

        /// <summary>
        /// Forgets every remembered answer. Called when a grant is added or withdrawn.
        /// </summary>
        public static void Invalidate()
        {
            Interlocked.Increment(ref _version);
        }

        /// <summary>
        /// Determines whether anything is to be narrowed: somebody is acting, and not on the
        /// system's behalf.
        /// </summary>
        /// <returns><see langword="true"/> when the reads are narrowed.</returns>
        private static bool Applies()
        {
            return CoreHub.PermissionManager is not null
                && CoreHub.SessionManager?.HasCaller == true
                && CoreHub.SecurityLevelManager?.IsUnrestricted != true;
        }

        /// <summary>
        /// Returns the refused set of the current caller, remembered beside the request.
        /// </summary>
        /// <param name="kind">Whether classes or workspaces are asked for.</param>
        /// <param name="permission">The permission required.</param>
        /// <returns>The refused ids.</returns>
        private static IReadOnlySet<Guid> Refused(Kind kind, Type permission)
        {
            var identityId = CoreHub.SessionManager.GetCurrentIdentityId(null);

            IReadOnlySet<Guid> compute() => kind switch
            {
                Kind.Class => CoreHub.PermissionManager.GetRefusedClassIds(identityId, permission),
                Kind.Insight => CoreHub.PermissionManager.GetRefusedIds(PermissionScope.Insight, identityId, permission),
                _ => CoreHub.PermissionManager.GetRefusedWorkspaceIds(identityId, permission)
            };

            // a BeginIdentity scope outside a request has nothing to remember beside
            if (WebEx.CurrentRequest is not { } request)
            {
                return compute();
            }

            // a new class inherits the workspace grants even when the grants themselves stay
            // unchanged, and a new workspace joins the candidates of an administrative permission
            return RequestReadCache.Get(
                request,
                nameof(ContentVisibility),
                (kind, identityId, permission, Volatile.Read(ref _version)),
                compute,
                typeof(PermissionAssignment),
                typeof(Identity),
                typeof(IdentityGroupMembership),
                typeof(Group),
                typeof(Organization),
                typeof(Class),
                typeof(Workspace));
        }

        /// <summary>
        /// What a refused set is a set of.
        /// </summary>
        private enum Kind
        {
            Class,
            Workspace,
            Insight
        }
    }
}
