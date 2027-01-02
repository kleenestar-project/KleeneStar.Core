using KleeneStar.Model;
using KleeneStar.Model.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Manages the organizations.
    /// </summary>
    public sealed class OrganizationManager : IOrganizationManager
    {
        /// <summary>
        /// Raised after an organization was created.
        /// </summary>
        public event EventHandler<Organization> OrganizationAdded;

        /// <summary>
        /// Raised after an organization was changed.
        /// </summary>
        public event EventHandler<Organization> OrganizationUpdated;

        /// <summary>
        /// Raised after an organization was removed.
        /// </summary>
        public event EventHandler<Organization> OrganizationRemoved;

        /// <summary>
        /// Creates the manager; called by the component hub.
        /// </summary>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private OrganizationManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
        }

        /// <summary>
        /// Reads all organizations.
        /// </summary>
        /// <returns>The organizations ordered by name.</returns>
        public IReadOnlyList<Organization> GetOrganizations()
        {
            return ModelHub.GetOrganizations();
        }

        /// <summary>
        /// Reads the organizations an account belongs to.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The organizations.</returns>
        public IReadOnlyList<Organization> GetOrganizationsOf(Guid identityId)
        {
            var identity = identityId == Guid.Empty ? null : CoreHub.IdentityManager.GetIdentity(identityId);

            return identity?.State == IdentityState.Active ? Belonging(identity, GetOrganizations()) : [];
        }

        /// <summary>
        /// Returns the organizations an account belongs to.
        /// </summary>
        /// <param name="identity">The account with its groups.</param>
        /// <param name="all">All organizations.</param>
        /// <returns>The organizations, those above them included; none for an account that is not
        /// active.</returns>
        internal static IReadOnlyList<Organization> Belonging(Identity identity, IReadOnlyList<Organization> all)
        {
            if (identity.State != IdentityState.Active)
            {
                return [];
            }

            var groups = ActiveGroupsOf(identity).ToHashSet();
            var found = new HashSet<Guid>();
            var open = new Queue<Organization>(all.Where(x => x.IdentityIds.Contains(identity.Id)
                || (identity.TenantId is Guid tenantId && x.TenantIds.Contains(tenantId))
                || x.GroupIds.Any(groups.Contains)));

            // who belongs to a sub-organization belongs to every organization above it
            while (open.TryDequeue(out var organization))
            {
                if (found.Add(organization.Id) && all.FirstOrDefault(x => x.Id == organization.ParentId) is { } parent)
                {
                    open.Enqueue(parent);
                }
            }

            return [.. all.Where(x => found.Contains(x.Id))];
        }

        /// <summary>
        /// Returns the groups through which an account belongs to an organization: the active
        /// ones, since a disabled group carries nothing.
        /// </summary>
        /// <param name="identity">The account.</param>
        /// <returns>The identifiers of the groups.</returns>
        internal static IEnumerable<Guid> ActiveGroupsOf(Identity identity)
        {
            return (identity.GroupMemberships ?? [])
                .Where(x => x.Group is { State: GroupState.Active })
                .Select(x => x.Group.Id);
        }

        /// <summary>
        /// Returns the sub-organizations of an organization, on every level.
        /// </summary>
        /// <param name="organizationId">The organization.</param>
        /// <returns>The organizations beneath it, nearest first.</returns>
        public IReadOnlyList<Organization> GetDescendantsOf(Guid organizationId)
        {
            var all = GetOrganizations();
            var seen = new HashSet<Guid> { organizationId };
            var found = new List<Organization>();
            var open = new Queue<Guid>([organizationId]);

            while (open.TryDequeue(out var parentId))
            {
                // an organization already seen is not walked again, whatever the data says
                foreach (var child in all.Where(x => x.ParentId == parentId && seen.Add(x.Id)))
                {
                    found.Add(child);
                    open.Enqueue(child.Id);
                }
            }

            return found;
        }

        /// <summary>
        /// Reads the groups an account is a member of.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The identifiers of the groups.</returns>
        public IReadOnlySet<Guid> GroupsOf(Guid identityId)
        {
            return CoreHub.IdentityManager
                .GetIdentities(new Query<Identity>().WhereEquals(x => x.Id, identityId))
                .SelectMany(x => x.GroupMemberships)
                .Where(x => x.Group != null)
                .Select(x => x.Group.Id)
                .ToHashSet();
        }

        /// <summary>
        /// Reads the active accounts of an organization.
        /// </summary>
        /// <param name="organization">The organization.</param>
        /// <returns>The identifiers of the accounts.</returns>
        public IReadOnlySet<Guid> MembersOf(Organization organization)
        {
            ArgumentNullException.ThrowIfNull(organization);

            // who belongs to a sub-organization belongs here too
            var family = GetDescendantsOf(organization.Id).Prepend(organization).ToList();
            var identities = family.SelectMany(x => x.IdentityIds).ToHashSet();
            var tenants = family.SelectMany(x => x.TenantIds).ToHashSet();
            var groups = family.SelectMany(x => x.GroupIds).ToHashSet();

            return CoreHub.IdentityManager
                .GetIdentities(new Query<Identity>())
                .Where(x => x.State == IdentityState.Active)
                .Where(x => identities.Contains(x.Id)
                    || (x.TenantId is Guid tenantId && tenants.Contains(tenantId))
                    || ActiveGroupsOf(x).Any(groups.Contains))
                .Select(x => x.Id)
                .ToHashSet();
        }

        /// <summary>
        /// Stores a new organization.
        /// </summary>
        /// <param name="organization">The organization.</param>
        public void Add(Organization organization)
        {
            ArgumentNullException.ThrowIfNull(organization);

            CheckParent(organization);
            organization.Created = organization.Updated = DateTime.UtcNow;
            ModelHub.Add(organization);
            OrganizationAdded?.Invoke(this, organization);
        }

        /// <summary>
        /// Stores the changes of an organization.
        /// </summary>
        /// <param name="organization">The organization.</param>
        public void Update(Organization organization)
        {
            ArgumentNullException.ThrowIfNull(organization);

            CheckParent(organization);
            organization.Updated = DateTime.UtcNow;
            ModelHub.Update(organization);
            OrganizationUpdated?.Invoke(this, organization);
        }

        /// <summary>
        /// Removes an organization and what was shared with it.
        /// </summary>
        /// <param name="organizationId">The organization.</param>
        /// <returns>False when there is no such organization.</returns>
        public bool Remove(Guid organizationId)
        {
            var existing = GetOrganizations().FirstOrDefault(x => x.Id == organizationId);
            if (existing is null)
            {
                return false;
            }

            foreach (var share in ModelHub.GetObjectAudienceShares().Where(x => x.OrganizationId == organizationId))
            {
                ModelHub.Remove(share);
            }

            // the sub-organizations move up to where the removed one stood
            foreach (var child in GetOrganizations().Where(x => x.ParentId == organizationId))
            {
                child.ParentId = existing.ParentId;
                Update(child);
            }

            ModelHub.Remove(existing);
            OrganizationRemoved?.Invoke(this, existing);

            return true;
        }

        /// <summary>
        /// Refuses a parent that does not exist or would close a circle.
        /// </summary>
        /// <param name="organization">The organization about to be written.</param>
        /// <exception cref="InvalidOperationException">The parent cannot be taken.</exception>
        private void CheckParent(Organization organization)
        {
            if (organization.ParentId is not Guid parentId)
            {
                return;
            }

            if (parentId == organization.Id
                || GetDescendantsOf(organization.Id).Any(x => x.Id == parentId)
                || GetOrganizations().All(x => x.Id != parentId))
            {
                throw new InvalidOperationException("The organization cannot be placed beneath that one.");
            }
        }

        /// <summary>
        /// Releases the manager.
        /// </summary>
        public void Dispose()
        {
        }
    }
}
