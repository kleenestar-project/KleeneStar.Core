using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The organizations: circles of tenants, groups and single accounts.
    /// </summary>
    public interface IOrganizationManager : IComponentManager
    {
        /// <summary>
        /// Raised after an organization was created.
        /// </summary>
        event EventHandler<Organization> OrganizationAdded;

        /// <summary>
        /// Raised after an organization was changed.
        /// </summary>
        event EventHandler<Organization> OrganizationUpdated;

        /// <summary>
        /// Raised after an organization was removed.
        /// </summary>
        event EventHandler<Organization> OrganizationRemoved;

        /// <summary>
        /// Reads all organizations.
        /// </summary>
        /// <returns>The organizations ordered by name.</returns>
        IReadOnlyList<Organization> GetOrganizations();

        /// <summary>
        /// Reads the organizations an account belongs to.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The organizations.</returns>
        IReadOnlyList<Organization> GetOrganizationsOf(Guid identityId);

        /// <summary>
        /// Returns the sub-organizations of an organization, on every level.
        /// </summary>
        /// <param name="organizationId">The organization.</param>
        /// <returns>The organizations beneath it, nearest first.</returns>
        IReadOnlyList<Organization> GetDescendantsOf(System.Guid organizationId);

        /// <summary>
        /// Reads the groups an account is a member of.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The identifiers of the groups.</returns>
        IReadOnlySet<Guid> GroupsOf(Guid identityId);

        /// <summary>
        /// Reads the active accounts of an organization.
        /// </summary>
        /// <param name="organization">The organization.</param>
        /// <returns>The identifiers of the accounts.</returns>
        IReadOnlySet<Guid> MembersOf(Organization organization);

        /// <summary>
        /// Stores a new organization.
        /// </summary>
        /// <param name="organization">The organization.</param>
        void Add(Organization organization);

        /// <summary>
        /// Stores the changes of an organization.
        /// </summary>
        /// <param name="organization">The organization.</param>
        void Update(Organization organization);

        /// <summary>
        /// Removes an organization and what was shared with it.
        /// </summary>
        /// <param name="organizationId">The organization.</param>
        /// <returns>False when there is no such organization.</returns>
        bool Remove(Guid organizationId);
    }
}
