using KleeneStar.Model.Entities;
using System;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Resolves the assignee the assign and estimate dialog of a scrum backlog sends into the
    /// account an item is assigned to. Both scrum backlogs (of a workspace and of an insight)
    /// write the assignment through it.
    /// </summary>
    public static class ScrumAssignee
    {
        /// <summary>
        /// Resolves the sent assignee: none clears the assignment, an active account is
        /// assigned, and an id that names no active account keeps the current assignee.
        /// </summary>
        /// <param name="sent">The account id the dialog sent, or <see langword="null"/> or empty for none.</param>
        /// <param name="current">The current assignee of the item.</param>
        /// <returns>The assignee to store.</returns>
        public static Guid? Resolve(string sent, Guid? current)
        {
            if (string.IsNullOrWhiteSpace(sent))
            {
                return null;
            }

            if (!Guid.TryParse(sent, out var id) || id == Guid.Empty)
            {
                return current;
            }

            return id == current || CoreHub.IdentityManager.GetIdentity(id) is { State: IdentityState.Active }
                ? id
                : current;
        }
    }
}
