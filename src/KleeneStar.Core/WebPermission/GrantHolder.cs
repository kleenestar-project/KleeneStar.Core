using KleeneStar.Model.Entities;
using System;
using System.Linq;

namespace KleeneStar.Core.WebPermission
{
    /// <summary>
    /// What a grant or a share can name.
    /// </summary>
    public enum GrantHolderKind
    {
        /// <summary>
        /// A group: every active member, the built-in groups by their implicit membership.
        /// </summary>
        Group,

        /// <summary>
        /// An organization: every active account belonging to it or to one beneath it.
        /// </summary>
        Organization,

        /// <summary>
        /// A single account.
        /// </summary>
        Identity
    }

    /// <summary>
    /// The group, organization or account an id of a grant or a share names. The ids of the three
    /// are unique among each other, so an id alone tells which one it is.
    /// </summary>
    /// <param name="Kind">What the id names.</param>
    /// <param name="Id">The id.</param>
    /// <param name="Name">The name to show.</param>
    public sealed record GrantHolder(GrantHolderKind Kind, Guid Id, string Name)
    {
        /// <summary>
        /// Finds what an id names.
        /// </summary>
        /// <param name="id">The id of a group, an organization or an account.</param>
        /// <returns>The holder, or null when the id names none of them.</returns>
        public static GrantHolder Find(Guid id)
        {
            if (id == Guid.Empty)
            {
                return null;
            }

            if (CoreHub.GroupManager?.GetGroup(id) is { } group)
            {
                return new GrantHolder(GrantHolderKind.Group, id, group.Name);
            }

            if (CoreHub.IdentityManager?.GetIdentity(id) is { } identity)
            {
                return new GrantHolder(GrantHolderKind.Identity, id, NameOf(identity));
            }

            return CoreHub.OrganizationManager?.GetOrganizations().FirstOrDefault(x => x.Id == id) is { } organization
                ? new GrantHolder(GrantHolderKind.Organization, id, organization.Name)
                : null;
        }

        /// <summary>
        /// Returns the name an account is listed under: its display name, else its user name.
        /// </summary>
        /// <param name="identity">The account.</param>
        /// <returns>The name.</returns>
        public static string NameOf(Identity identity)
        {
            return string.IsNullOrWhiteSpace(identity?.Name) ? identity?.UserName : identity.Name;
        }
    }
}
