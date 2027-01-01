using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// A change of an object without what was changed.
    /// </summary>
    /// <param name="Number">The number of the revision.</param>
    /// <param name="Date">When it was made, in UTC.</param>
    /// <param name="Author">Who made it, or <see langword="null"/> for the system.</param>
    /// <param name="Type">What kind of change it is.</param>
    /// <param name="Message">What its author noted about it, or <see langword="null"/>.</param>
    public sealed record EditorObjectChange(int Number, DateTime Date, string Author, CommitType Type, string Message);

    /// <summary>
    /// Somebody who changed an object.
    /// </summary>
    /// <param name="Name">The name.</param>
    /// <param name="Changes">The number of their changes.</param>
    /// <param name="Last">When they made the last one, in UTC.</param>
    public sealed record EditorObjectContributor(string Name, int Changes, DateTime Last);

    /// <summary>
    /// Reads the history of a page for the add-on <c>ks-history</c>: its changes and who made
    /// them.
    /// </summary>
    /// <remarks>
    /// The commits are read without their changes, so no value of a field is even loaded. A
    /// reader who may not read the history of the class (<c>ObjectReadHistoryPermission</c>) gets
    /// no answer, like one who may not read the object.
    /// </remarks>
    public static class EditorObjectHistory
    {
        /// <summary>
        /// The most rows a view shows.
        /// </summary>
        public const int MaxRows = 100;

        /// <summary>
        /// Returns whether the reader may read the history of an object.
        /// </summary>
        /// <param name="object">The object, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when they may.</returns>
        public static bool MayRead(Model.Entities.Object @object)
        {
            return @object is not null && !ContentVisibility.ClassesWithoutHistory().Contains(@object.ClassId);
        }

        /// <summary>
        /// Reads the last changes of an object.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="max">The number of changes (1 to <see cref="MaxRows"/>).</param>
        /// <returns>The changes, the last one first, or <see langword="null"/> when the reader may
        /// not read them.</returns>
        public static IReadOnlyList<EditorObjectChange> Changes(Model.Entities.Object @object, int max)
        {
            return MayRead(@object)
                ? [.. CoreHub.CommitManager
                    .GetCommitsAfter(@object.Id, 0, Math.Clamp(max, 1, MaxRows))
                    .OrderByDescending(x => x.Number)
                    .Select(x => new EditorObjectChange(x.Number, x.Created, AuthorOf(x), x.Type, string.IsNullOrWhiteSpace(x.Message) ? null : x.Message.Trim()))]
                : null;
        }

        /// <summary>
        /// Reads who changed an object. Changes of the system have no author and are left out.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="max">The number of people (1 to <see cref="MaxRows"/>).</param>
        /// <returns>The people, the one with the most changes first, or <see langword="null"/>
        /// when the reader may not read them.</returns>
        public static IReadOnlyList<EditorObjectContributor> Contributors(Model.Entities.Object @object, int max)
        {
            return MayRead(@object)
                ? [.. CoreHub.CommitManager
                    .GetCommitsAfter(@object.Id, 0, int.MaxValue)
                    .Where(x => !string.IsNullOrWhiteSpace(AuthorOf(x)))
                    .GroupBy(x => x.CreatedById?.ToString() ?? AuthorOf(x))
                    .Select(x => new EditorObjectContributor(AuthorOf(x.MaxBy(c => c.Number)), x.Count(), x.Max(c => c.Created)))
                    .OrderByDescending(x => x.Changes)
                    .ThenByDescending(x => x.Last)
                    .ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Take(Math.Clamp(max, 1, MaxRows))]
                : null;
        }

        /// <summary>
        /// Returns the name of the author of a commit: the current one of the account, else the
        /// one it had then.
        /// </summary>
        /// <param name="commit">The commit.</param>
        /// <returns>The name, or <see langword="null"/>.</returns>
        private static string AuthorOf(Commit commit)
        {
            return commit.CreatedBy?.Name ?? commit.CreatedByName;
        }
    }
}
