using KleeneStar.Model.Entities;
using System;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The write protection of an archived workspace: its content can be read, but nobody changes
    /// it until the workspace is active again.
    /// </summary>
    /// <remarks>
    /// <see cref="PermissionManager"/> refuses every permission that writes content, to the owner
    /// and the administrators as well. Administering the workspace stays possible, or nobody could
    /// restore it. Code that acts without asking for a permission (rules, imports, the portal's own
    /// access rule) asks here.
    /// </remarks>
    public static class WorkspaceArchive
    {
        /// <summary>
        /// The reason a write is refused that would add an object to an archived workspace.
        /// </summary>
        internal const string ReadOnly = "An archived workspace takes no new objects.";

        /// <summary>
        /// Determines whether a workspace is archived.
        /// </summary>
        /// <param name="workspaceId">The workspace.</param>
        /// <returns><see langword="true"/> when its content is read-only.</returns>
        public static bool IsArchived(Guid workspaceId)
        {
            return CoreHub.WorkspaceManager?.GetWorkspace(workspaceId)?.State == WorkspaceState.Archived;
        }
    }
}
