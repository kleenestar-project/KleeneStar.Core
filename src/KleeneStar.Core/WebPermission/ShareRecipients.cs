using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebPermission
{
    /// <summary>
    /// The rules of sharing a personal resource (a hierarchy path, a saved search): two lists of
    /// account and group ids, chosen in the two fields of the <i>Share</i> tab of its dialog -
    /// <b>view</b> and <b>edit</b>. Whoever may edit may also view.
    /// </summary>
    /// <remarks>
    /// A share is a list on the resource rather than a grant. The view list makes the resource
    /// visible to whom it names; the edit list also lets them change its content. Deleting the
    /// resource and changing either list stay with its owner. The group of signed-in accounts stands for
    /// everyone signed in; the anonymous group is never a recipient, because these resources
    /// are settings of signed-in users. The owner needs no share and is never listed.
    /// </remarks>
    public static class ShareRecipients
    {
        /// <summary>
        /// Returns the ids a share must name to reach an identity: its groups, implicit ones
        /// included, and - for a signed-in account - the account itself.
        /// </summary>
        /// <param name="identityId">The account identifier or <see cref="Guid.Empty"/> for a visitor.</param>
        /// <returns>The identifiers a share is matched against.</returns>
        public static IReadOnlySet<Guid> Principals(Guid identityId)
        {
            var principals = PermissionManager.GroupsOf(identityId).ToHashSet();

            if (principals.Contains(Group.AuthenticatedId))
            {
                principals.Add(identityId);
            }

            return principals;
        }

        /// <summary>
        /// Returns whether a share list reaches one of the given principals.
        /// </summary>
        /// <param name="sharedWith">The share list, may be null.</param>
        /// <param name="principals">The ids reaching the identity (<see cref="Principals"/>).</param>
        /// <returns><see langword="true"/> when the list names one of them.</returns>
        public static bool Reaches(IEnumerable<Guid> sharedWith, IReadOnlySet<Guid> principals)
        {
            return principals is not null && (sharedWith ?? []).Any(principals.Contains);
        }

        /// <summary>
        /// Returns whether the share lists let one of the given principals view the resource:
        /// either list reaches them, since editing includes viewing.
        /// </summary>
        /// <param name="view">The view list, may be null.</param>
        /// <param name="edit">The edit list, may be null.</param>
        /// <param name="principals">The ids reaching the identity (<see cref="Principals"/>).</param>
        /// <returns><see langword="true"/> when the resource may be viewed.</returns>
        public static bool MayView(IEnumerable<Guid> view, IEnumerable<Guid> edit, IReadOnlySet<Guid> principals)
        {
            return Reaches(view, principals) || Reaches(edit, principals);
        }

        /// <summary>
        /// Returns whether the edit list lets one of the given principals change the resource.
        /// </summary>
        /// <param name="edit">The edit list, may be null.</param>
        /// <param name="principals">The ids reaching the identity (<see cref="Principals"/>).</param>
        /// <returns><see langword="true"/> when the resource may be changed.</returns>
        public static bool MayEdit(IEnumerable<Guid> edit, IReadOnlySet<Guid> principals)
        {
            return Reaches(edit, principals);
        }

        /// <summary>
        /// Cleans the two submitted lists (<see cref="Recipients"/>) and leaves a recipient of the
        /// edit list out of the view list, since editing includes viewing.
        /// </summary>
        /// <param name="view">The submitted view list.</param>
        /// <param name="edit">The submitted edit list.</param>
        /// <param name="ownerId">The owner, who needs no share.</param>
        /// <returns>The view and the edit list to store.</returns>
        public static (List<Guid> View, List<Guid> Edit) Split(IEnumerable<Guid> view, IEnumerable<Guid> edit, Guid ownerId)
        {
            var editors = Recipients(edit, ownerId);
            var viewers = Recipients(view, ownerId).Where(x => !editors.Contains(x)).ToList();

            return (viewers, editors);
        }

        /// <summary>
        /// Keeps of the submitted recipients those that exist: accounts other than the owner, and
        /// groups. The signed-in users are a group by definition (implicit membership), so they
        /// are kept without a lookup; the anonymous group is dropped.
        /// </summary>
        /// <param name="ids">The submitted ids.</param>
        /// <param name="ownerId">The owner, who needs no share.</param>
        /// <returns>The recipients, in the order submitted, without duplicates.</returns>
        public static List<Guid> Recipients(IEnumerable<Guid> ids, Guid ownerId)
        {
            var result = new List<Guid>();

            foreach (var id in ids ?? [])
            {
                if (id == Guid.Empty || id == ownerId || id == Group.AnonymousId || result.Contains(id))
                {
                    continue;
                }

                if (id == Group.AuthenticatedId
                    || CoreHub.GroupManager?.GetGroup(id) is not null
                    || CoreHub.IdentityManager?.GetIdentity(id) is not null)
                {
                    result.Add(id);
                }
            }

            return result;
        }
    }
}
