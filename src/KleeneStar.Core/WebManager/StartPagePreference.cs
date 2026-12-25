using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;
using System;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebCore.WebUri;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The start page an account chose for itself: the built-in one, or the home page of a
    /// workspace it may read.
    /// </summary>
    /// <remarks>
    /// Only the workspace id is stored, in the identity's key/value preferences. Whether the
    /// workspace can still be opened is asked every time the start page is called, so a choice
    /// that was deleted, archived or withdrawn falls back to the built-in page and applies again
    /// once it is readable.
    /// </remarks>
    public static class StartPagePreference
    {
        private const string Scope = "profile.startpage";
        private const string Key = "workspace";

        /// <summary>
        /// The name of the field the profile form posts.
        /// </summary>
        public const string Field = "StartPage";

        /// <summary>
        /// The id the selection carries for the built-in start page.
        /// </summary>
        public static readonly Guid BuiltIn = Guid.Parse("8C0B7B52-6F0B-4B1E-9C57-2D4B5E0F3A11");

        /// <summary>
        /// Returns the workspace an account chose.
        /// </summary>
        /// <param name="identityId">The account.</param>
        /// <returns>The workspace id, or <see cref="BuiltIn"/> when none was chosen.</returns>
        public static Guid Get(Guid identityId)
        {
            var value = identityId == Guid.Empty ? null : CoreHub.SessionManager?.GetValue(identityId, Scope, Key);

            return Guid.TryParse(value, out var workspaceId) ? workspaceId : BuiltIn;
        }

        /// <summary>
        /// Stores the choice of an account.
        /// </summary>
        /// <param name="identityId">The account; <see cref="Guid.Empty"/> stores nothing.</param>
        /// <param name="workspaceId">The workspace, or <see cref="BuiltIn"/>.</param>
        public static void Save(Guid identityId, Guid workspaceId)
        {
            if (identityId == Guid.Empty)
            {
                return;
            }

            CoreHub.SessionManager.SetValue
            (
                identityId,
                Scope,
                Key,
                workspaceId == BuiltIn || workspaceId == Guid.Empty ? null : workspaceId.ToString()
            );
        }

        /// <summary>
        /// Determines whether a workspace can serve as the caller's start page: it exists, is
        /// active and the caller may read it.
        /// </summary>
        /// <param name="workspace">The workspace, may be absent.</param>
        /// <returns><see langword="true"/> when it can be chosen.</returns>
        public static bool IsEligible(Workspace workspace)
        {
            return workspace is not null
                && workspace.State == WorkspaceState.Active
                && ContentVisibility.MayRead(workspace.Id);
        }

        /// <summary>
        /// Returns the workspace that replaces the built-in start page for the caller.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The workspace, or <see langword="null"/> for the built-in page.</returns>
        public static Workspace GetWorkspace(IRequest request)
        {
            var workspaceId = Get(CoreHub.SessionManager.GetCurrentIdentityId(request));

            if (workspaceId == BuiltIn)
            {
                return null;
            }

            var workspace = CoreHub.WorkspaceManager.GetWorkspace(workspaceId);

            return IsEligible(workspace) ? workspace : null;
        }

        /// <summary>
        /// Returns the address the start page sends the caller to.
        /// </summary>
        /// <param name="request">The request.</param>
        /// <returns>The address, or <see langword="null"/> for the built-in page.</returns>
        public static IUri GetUri(IRequest request)
        {
            return PersonalWorkspaces.UriOf(GetWorkspace(request));
        }
    }
}
