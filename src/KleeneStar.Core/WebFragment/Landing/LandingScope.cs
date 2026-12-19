using KleeneStar.Core.WebManager;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebFragment.Landing
{
    /// <summary>
    /// The three personal slices of the object set the landing page names as entry paths:
    /// what is mine, what was shared with me, and what I am watching.
    /// </summary>
    /// <remarks>
    /// The slices are defined once here because two callers need the same definition and
    /// must not disagree: the entry-path card prints the size of a slice, and the page
    /// behind the card lists it. A card that promises eleven and a page that shows nine is
    /// worse than no card at all. The page does cap what it renders, but it counts through
    /// the same definition and says so when the cap bites.
    /// <para>
    /// Every builder hands back a fresh query, and the cap is a parameter rather than
    /// something a caller adds afterwards: a query that already carries paging counts the
    /// page instead of the slice - the trap the count helpers on the managers warn about.
    /// </para>
    /// </remarks>
    internal static class LandingScope
    {
        /// <summary>
        /// Builds the query of the active objects with the supplied ids, newest change
        /// first. Backs the shared and the watched slice, both of which are named by their
        /// link rows rather than by a property of the object.
        /// </summary>
        /// <param name="ids">The ids to fetch.</param>
        /// <param name="max">The page size, or <c>0</c> for the whole slice (used when counting).</param>
        /// <returns>The query.</returns>
        public static IQuery<Model.Entities.Object> BuildIdQuery(Guid[] ids, int max = 0)
        {
            var query = new Query<Model.Entities.Object>()
                .Where(x => ids.Contains(x.Id))
                .Where(x => x.State == Model.Entities.WorkspaceState.Active)
                .OrderByDesc(x => x.Updated);

            return max > 0 ? query.WithPaging(0, max) : query;
        }

        /// <summary>
        /// Returns the ids of the objects shared with the supplied identity.
        /// </summary>
        /// <param name="shareManager">The share manager. Cannot be null.</param>
        /// <param name="identityId">The identity the shares point at.</param>
        /// <returns>The distinct object ids. The array may be empty.</returns>
        public static Guid[] GetSharedIds(IShareManager shareManager, Guid identityId)
        {
            var query = new Query<Model.Entities.ObjectShare>()
                .WhereEquals(x => x.IdentityId, identityId);

            return [.. shareManager.GetShares(query)
                .Select(x => x.ObjectId)
                .Distinct()];
        }

        /// <summary>
        /// How long something counts as recent for a badge of the shared slice.
        /// </summary>
        public static readonly TimeSpan RecentWindow = TimeSpan.FromDays(7);

        /// <summary>
        /// Notes on each of the supplied objects when it was shared with the identity, and
        /// badges it <i>New</i> when that was within <see cref="RecentWindow"/>, or
        /// <i>Updated</i> when it has changed since it was shared and that change is recent.
        /// </summary>
        /// <remarks>
        /// One definition for the table's column and the page's summary, so the badges in the
        /// rows add up to the figures above them. An object shared more than once with the same
        /// identity counts from the first share.
        /// </remarks>
        /// <param name="shareManager">The share manager. Cannot be null.</param>
        /// <param name="entries">The objects to annotate.</param>
        /// <param name="identityId">The identity the shares point at.</param>
        /// <param name="meta">Phrases the moment of sharing for the row (may return null).</param>
        /// <returns>The notes by object id; objects without a share are missing.</returns>
        public static IReadOnlyDictionary<Guid, LandingScopeNote> AnnotateShares
        (
            IShareManager shareManager,
            IReadOnlyList<Model.Entities.Object> entries,
            Guid identityId,
            Func<DateTime, string> meta
        )
        {
            var notes = new Dictionary<Guid, LandingScopeNote>();

            if (entries is null || entries.Count == 0)
            {
                return notes;
            }

            var ids = entries.Select(x => x.Id).ToArray();
            var shared = shareManager
                .GetShares(new Query<Model.Entities.ObjectShare>()
                    .WhereEquals(x => x.IdentityId, identityId)
                    .Where(x => ids.Contains(x.ObjectId)))
                .GroupBy(x => x.ObjectId)
                .ToDictionary(x => x.Key, x => x.Min(s => s.Created));

            var now = DateTime.UtcNow;

            foreach (var entry in entries)
            {
                if (!shared.TryGetValue(entry.Id, out var since))
                {
                    continue;
                }

                var text = meta?.Invoke(since);

                if (now - since <= RecentWindow)
                {
                    notes[entry.Id] = new LandingScopeNote(text, "kleenestar.core:landing.shared.badge.new", "primary", "kleenestar.core:landing.shared.summary.new");
                }
                else if (entry.Updated > since.AddMinutes(1) && now - entry.Updated <= RecentWindow)
                {
                    notes[entry.Id] = new LandingScopeNote(text, "kleenestar.core:landing.shared.badge.updated", "info", "kleenestar.core:landing.shared.summary.updated");
                }
                else
                {
                    notes[entry.Id] = new LandingScopeNote(text);
                }
            }

            return notes;
        }

        /// <summary>
        /// Returns the ids of the objects the supplied identity is watching.
        /// </summary>
        /// <param name="watcherManager">The watcher manager. Cannot be null.</param>
        /// <param name="identityId">The watching identity.</param>
        /// <returns>The distinct object ids. The array may be empty.</returns>
        public static Guid[] GetWatchedIds(IWatcherManager watcherManager, Guid identityId)
        {
            var query = new Query<Model.Entities.ObjectWatcher>()
                .WhereEquals(x => x.IdentityId, identityId);

            return [.. watcherManager.GetWatchers(query)
                .Select(x => x.ObjectId)
                .Distinct()];
        }
    }
}
