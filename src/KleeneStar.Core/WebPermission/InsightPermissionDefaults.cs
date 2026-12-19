using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;

namespace KleeneStar.Core.WebPermission
{
    /// <summary>
    /// The grants an insight receives with its first grant, so administering it never locks
    /// anybody out: the installation's administrators administer it, signed-in users use and
    /// arrange it - the defaults of a workspace (<c>WorkspacePermissionDefaults</c>).
    /// </summary>
    /// <remarks>
    /// An insight without any grant is open: every signed-in caller holds every insight
    /// permission on it. The first grant makes it administered, after which only the grants
    /// apply - a lone "Support may view" would leave nobody else, administrators included, able
    /// to read the insight or to manage its grants. Writing these defaults beside the first grant
    /// keeps what was open open and shows it as rows of the permission dialog; restricting the
    /// insight is then removing the row of the signed-in users.
    /// </remarks>
    public static class InsightPermissionDefaults
    {
        /// <summary>
        /// The policy that administers an insight.
        /// </summary>
        public const string AdminPolicy = "insight_admin_policy";

        /// <summary>
        /// The policy that uses and arranges an insight.
        /// </summary>
        public const string EditPolicy = "insight_edit_policy";

        /// <summary>
        /// Gets the default grants, as pairs of group and policy.
        /// </summary>
        public static IReadOnlyList<(Guid GroupId, string Policy)> Grants { get; } =
        [
            (Group.AdministratorsId, AdminPolicy),
            (Group.AuthenticatedId, EditPolicy)
        ];
    }
}
