using KleeneStar.Core.WebControl;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Linq;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// What a write of an object is judged by beyond the caller's permission. The form endpoint
    /// and every writer without a form ask here, so a rule holds whichever way an object is
    /// written.
    /// </summary>
    public static class ObjectWriteRules
    {
        /// <summary>
        /// Determines whether an object may be created below another one: the home page of a
        /// workspace is not part of the page tree. It is read unrestricted, so the rule also
        /// holds for a home page the caller cannot read.
        /// </summary>
        /// <param name="parentId">The parent.</param>
        /// <returns><see langword="true"/> when it may be a parent.</returns>
        public static bool MayBeParent(Guid parentId)
        {
            return !CoreHub.WorkspaceManager.IsHome(ObjectHierarchy.Read(parentId));
        }

        /// <summary>
        /// Determines whether an identity may put a security level on an object: the level
        /// belongs to the class of the object and the identity is cleared for it. An unchanged
        /// level is no new decision, and clearing one is always allowed.
        /// </summary>
        /// <param name="classId">The class of the object.</param>
        /// <param name="current">The level the object has.</param>
        /// <param name="securityLevelId">The level it is to have.</param>
        /// <param name="identityId">The identity.</param>
        /// <returns><see langword="true"/> when the level may be set.</returns>
        public static bool MayAssignSecurityLevel(Guid classId, Guid? current, Guid securityLevelId, Guid identityId)
        {
            return securityLevelId == Guid.Empty
                || current == securityLevelId
                || (classId != Guid.Empty
                    && CoreHub.SecurityLevelManager.GetAssignableSecurityLevels(classId, identityId).Any(x => x.Id == securityLevelId));
        }

        /// <summary>
        /// Determines whether a value of a cascading reference is a complete path through the
        /// levels of its field. A path the object already has stays valid.
        /// </summary>
        /// <param name="db">The context the path is looked up in.</param>
        /// <param name="field">The field.</param>
        /// <param name="value">The submitted value.</param>
        /// <param name="previous">The stored value, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when the value may be stored.</returns>
        internal static bool IsReferencePath(KleeneStarDbContext db, Field field, string value, string previous)
        {
            var path = CascadingReference.ReadPath(value);

            if (path is { Length: 0 } && !field.Required)
            {
                return true;
            }

            if (path is { Length: > 0 } && previous is not null && path.SequenceEqual(CascadingReference.ReadPath(previous) ?? []))
            {
                return true;
            }

            var levels = CascadingReference.Read(field.ReferenceLevels);

            return path is { Length: > 0 } && path.Length == levels.Count && CascadingReference.Matches(db, levels, path);
        }
    }
}
