using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// A label and how it is used.
    /// </summary>
    /// <param name="Name">The label.</param>
    /// <param name="Count">The number of objects the reader may read that carry it.</param>
    /// <param name="LastUsed">When it was last put on one of them.</param>
    public sealed record ObjectLabel(string Name, int Count, DateTime LastUsed);

    /// <summary>
    /// Reads the labels in use.
    /// </summary>
    /// <remarks>
    /// Only the active objects the reader may read are looked at, for the count and for the time
    /// of the last use alike. A label that is on hidden objects alone is therefore not there at
    /// all, and nothing about the others tells that a hidden object carries them too.
    /// </remarks>
    public static class ObjectLabels
    {
        /// <summary>
        /// The number of objects whose readability is asked for in one read.
        /// </summary>
        private const int BatchSize = 500;

        /// <summary>
        /// Reads the labels of a workspace, of the objects a query selects, or of all objects.
        /// </summary>
        /// <param name="workspaceId">The workspace, or <see langword="null"/> for every one.</param>
        /// <param name="prefix">The beginning of the labels, or blank for all.</param>
        /// <param name="recent">Whether the label used last comes first instead of the first in
        /// the alphabet.</param>
        /// <param name="selection">The condition the objects have to meet, without a paging, or
        /// <see langword="null"/> for none.</param>
        /// <returns>The labels. Spellings that differ in case are one label.</returns>
        public static IReadOnlyList<ObjectLabel> Read(Guid? workspaceId, string prefix = null, bool recent = false, IQuery<Model.Entities.Object> selection = null)
        {
            IQuery<ObjectTag> query = new Query<ObjectTag>();
            var start = ObjectTag.Normalize(prefix);

            if (workspaceId is Guid id)
            {
                query = query.Where(x => x.Object.WorkspaceId == id);
            }

            if (!string.IsNullOrEmpty(start))
            {
                query = query.Where(x => x.Name.ToLower().StartsWith(start));
            }

            var tags = CoreHub.ObjectTagManager.GetTags(query).Where(x => !string.IsNullOrWhiteSpace(x.Name)).ToList();
            var readable = tags
                .Select(x => x.ObjectId)
                .Distinct()
                .Chunk(BatchSize)
                .SelectMany(x =>
                {
                    var ids = x.ToList();

                    return CoreHub.ObjectManager.GetObjectIds((selection ?? new Query<Model.Entities.Object>())
                        .Where(o => ids.Contains(o.Id))
                        .Where(o => o.State == WorkspaceState.Active));
                })
                .ToHashSet();

            var labels = tags
                .Where(x => readable.Contains(x.ObjectId))
                .GroupBy(x => ObjectTag.Normalize(x.Name), StringComparer.Ordinal)
                .Select(x => new ObjectLabel(x.Key, x.Select(t => t.ObjectId).Distinct().Count(), x.Max(t => t.Created)))
                .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase);

            return recent ? [.. labels.OrderByDescending(x => x.LastUsed)] : [.. labels];
        }
    }
}
