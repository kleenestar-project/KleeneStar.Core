using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebPage;

namespace KleeneStar.Core.WebFragment.Landing
{
    /// <summary>
    /// One of the four slices of the object set behind the entry paths of the start page - my
    /// issues, the organization's issues, what was shared with me, what I am watching - as the
    /// page and its list endpoint read it.
    /// </summary>
    /// <remarks>
    /// The page counts and summarizes the slice; the endpoint (<c>/api/1/landing/{key}</c>)
    /// answers the pages its list asks for through search and paging. Both read through the
    /// slice, so the figures above the list and the rows in it agree. Objects are read through
    /// <see cref="WebManager.IObjectManager"/>, so security levels apply as everywhere else.
    /// <para>
    /// Every slice says why a row is on the reader's list (<see cref="Annotate"/>): when it was
    /// shared, since when it is watched, whether it is assigned or raised. And every slice badges
    /// what deserves a look - new, or changed recently by somebody else - and counts those
    /// badges over the whole slice for the summary line, through the same rule.
    /// </para>
    /// <para>
    /// The slices are fixed, not an extension point, so they are instances rather than a catalog.
    /// </para>
    /// </remarks>
    public abstract class LandingSlice
    {
        /// <summary>
        /// The number of rows a page of a slice shows.
        /// </summary>
        public const int PageSize = 25;

        /// <summary>
        /// How long something counts as recent for a badge.
        /// </summary>
        public static readonly TimeSpan RecentWindow = LandingScope.RecentWindow;

        /// <summary>
        /// The issues assigned to the caller plus the ones they raised.
        /// </summary>
        public static readonly LandingSlice Mine = new MineSlice();

        /// <summary>
        /// Every issue of the organization the caller may read.
        /// </summary>
        public static readonly LandingSlice Organization = new OrganizationSlice();

        /// <summary>
        /// Everything another person has shared with the caller.
        /// </summary>
        public static readonly LandingSlice Shared = new SharedSlice();

        /// <summary>
        /// Everything the caller is watching.
        /// </summary>
        public static readonly LandingSlice Watched = new WatchedSlice();

        /// <summary>
        /// The resource key of the badge of an object somebody else changed recently.
        /// </summary>
        protected const string UpdatedBadge = "kleenestar.core:landing.scope.badge.updated";

        /// <summary>
        /// The resource key of the badge of a recent object.
        /// </summary>
        protected const string NewBadge = "kleenestar.core:landing.scope.badge.new";

        /// <summary>
        /// Gets the short key of the slice (<c>mine</c>, <c>organization</c>, <c>shared</c>, <c>watched</c>).
        /// </summary>
        public abstract string Key { get; }

        /// <summary>
        /// Narrows a query to the caller's slice.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="identityId">The calling identity, never <see cref="Guid.Empty"/>.</param>
        /// <returns>The narrowed query.</returns>
        protected abstract IQuery<Model.Entities.Object> Scope(IQuery<Model.Entities.Object> query, Guid identityId);

        /// <summary>
        /// Returns what the slice knows about its rows beyond the objects themselves: why a row
        /// is on the list and whether it deserves a look.
        /// </summary>
        /// <param name="entries">The objects of the page.</param>
        /// <param name="identityId">The calling identity.</param>
        /// <param name="request">The request, for translating.</param>
        /// <returns>The notes by object id; objects without a note are missing.</returns>
        public abstract IReadOnlyDictionary<Guid, LandingScopeNote> Annotate
        (
            IReadOnlyList<Model.Entities.Object> entries,
            Guid identityId,
            IRequest request
        );

        /// <summary>
        /// Returns further parts of the page's summary line (already translated): how many rows
        /// carry each badge, over the whole slice.
        /// </summary>
        /// <param name="identityId">The calling identity.</param>
        /// <param name="renderContext">The render context, for translating.</param>
        /// <returns>The parts.</returns>
        public abstract IEnumerable<string> Summarize(Guid identityId, IRenderControlContext renderContext);

        /// <summary>
        /// Restricts a query to the active objects of the caller's slice.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <param name="identityId">The calling identity, never <see cref="Guid.Empty"/>.</param>
        /// <returns>The narrowed query.</returns>
        public IQuery<Model.Entities.Object> Narrow(IQuery<Model.Entities.Object> query, Guid identityId)
        {
            return Scope(query.Where(x => x.State == Model.Entities.WorkspaceState.Active), identityId);
        }

        /// <summary>
        /// Counts the whole slice of the caller, unfiltered.
        /// </summary>
        /// <param name="identityId">The calling identity.</param>
        /// <returns>The size of the slice; 0 for nobody.</returns>
        public int Count(Guid identityId)
        {
            return identityId == Guid.Empty
                ? 0
                : CoreHub.ObjectManager.CountObjects(Narrow(new Query<Model.Entities.Object>(), identityId));
        }

        /// <summary>
        /// Tells whether somebody other than the caller changed an object within the recent
        /// window - the rule of the <i>Updated</i> badge.
        /// </summary>
        /// <param name="entry">The object.</param>
        /// <param name="identityId">The calling identity.</param>
        /// <param name="now">The moment the rule is judged at.</param>
        /// <returns><see langword="true"/> when the badge applies.</returns>
        protected static bool ChangedByOthers(Model.Entities.Object entry, Guid identityId, DateTime now)
        {
            return now - entry.Updated <= RecentWindow
                && entry.UpdaterId is Guid updater
                && updater != Guid.Empty
                && updater != identityId;
        }

        /// <summary>
        /// Counts the objects of the slice somebody other than the caller changed recently, in the
        /// database.
        /// </summary>
        /// <param name="identityId">The calling identity.</param>
        /// <param name="renderContext">The render context, for translating.</param>
        /// <returns>The summary part, or nothing when there are none.</returns>
        protected IEnumerable<string> SummarizeChangedByOthers(Guid identityId, IRenderControlContext renderContext)
        {
            var since = DateTime.UtcNow - RecentWindow;
            var count = CoreHub.ObjectManager.CountObjects(Narrow(new Query<Model.Entities.Object>(), identityId)
                .Where(x => x.Updated >= since && x.UpdaterId != null && x.UpdaterId != identityId));

            return count > 0
                ? [LandingHtml.Count(renderContext, "kleenestar.core:landing.scope.summary.updated", count)]
                : [];
        }

        /// <summary>
        /// The issues assigned to the caller plus the ones they raised.
        /// </summary>
        private sealed class MineSlice : LandingSlice
        {
            /// <summary>
            /// Gets the short key of the slice.
            /// </summary>
            public override string Key => "mine";

            /// <summary>
            /// Narrows the query to the issues assigned to or raised by the caller.
            /// </summary>
            /// <param name="query">The query.</param>
            /// <param name="identityId">The calling identity.</param>
            /// <returns>The narrowed query.</returns>
            protected override IQuery<Model.Entities.Object> Scope(IQuery<Model.Entities.Object> query, Guid identityId)
            {
                return query
                    .Where(x => x.Kind == Model.Entities.ObjectKind.Issue)
                    .Where(x => x.AssigneeId == identityId || x.CreatorId == identityId);
            }

            /// <summary>
            /// Notes whether an issue is assigned to the caller or was raised by them, and badges
            /// what somebody else changed recently.
            /// </summary>
            /// <param name="entries">The objects of the page.</param>
            /// <param name="identityId">The calling identity.</param>
            /// <param name="request">The request, for translating.</param>
            /// <returns>The notes by object id.</returns>
            public override IReadOnlyDictionary<Guid, LandingScopeNote> Annotate(IReadOnlyList<Model.Entities.Object> entries, Guid identityId, IRequest request)
            {
                var now = DateTime.UtcNow;

                return entries.ToDictionary(x => x.Id, x => new LandingScopeNote
                (
                    I18N.Translate(request, x.AssigneeId == identityId
                        ? "kleenestar.core:landing.mine.meta.assigned"
                        : "kleenestar.core:landing.mine.meta.raised"),
                    ChangedByOthers(x, identityId, now) ? UpdatedBadge : null,
                    "info"
                ));
            }

            /// <summary>
            /// Counts the issues somebody else changed recently.
            /// </summary>
            /// <param name="identityId">The calling identity.</param>
            /// <param name="renderContext">The render context, for translating.</param>
            /// <returns>The summary parts.</returns>
            public override IEnumerable<string> Summarize(Guid identityId, IRenderControlContext renderContext)
            {
                return SummarizeChangedByOthers(identityId, renderContext);
            }
        }

        /// <summary>
        /// Every issue of the organization the caller may read, across workspaces.
        /// </summary>
        private sealed class OrganizationSlice : LandingSlice
        {
            /// <summary>
            /// Gets the short key of the slice.
            /// </summary>
            public override string Key => "organization";

            /// <summary>
            /// Narrows the query to issues; readability is the object manager's.
            /// </summary>
            /// <param name="query">The query.</param>
            /// <param name="identityId">The calling identity.</param>
            /// <returns>The narrowed query.</returns>
            protected override IQuery<Model.Entities.Object> Scope(IQuery<Model.Entities.Object> query, Guid identityId)
            {
                return query.Where(x => x.Kind == Model.Entities.ObjectKind.Issue);
            }

            /// <summary>
            /// Notes when an issue was raised, and badges the ones raised recently.
            /// </summary>
            /// <param name="entries">The objects of the page.</param>
            /// <param name="identityId">The calling identity.</param>
            /// <param name="request">The request, for translating.</param>
            /// <returns>The notes by object id.</returns>
            public override IReadOnlyDictionary<Guid, LandingScopeNote> Annotate(IReadOnlyList<Model.Entities.Object> entries, Guid identityId, IRequest request)
            {
                var now = DateTime.UtcNow;

                return entries.ToDictionary(x => x.Id, x => new LandingScopeNote
                (
                    I18N.Translate(request, "kleenestar.core:landing.organization.meta.raised", LandingHtml.Age(x.Created, request)),
                    now - x.Created <= RecentWindow ? NewBadge : null
                ));
            }

            /// <summary>
            /// Counts the issues raised recently.
            /// </summary>
            /// <param name="identityId">The calling identity.</param>
            /// <param name="renderContext">The render context, for translating.</param>
            /// <returns>The summary parts.</returns>
            public override IEnumerable<string> Summarize(Guid identityId, IRenderControlContext renderContext)
            {
                var since = DateTime.UtcNow - RecentWindow;
                var count = CoreHub.ObjectManager.CountObjects(Narrow(new Query<Model.Entities.Object>(), identityId)
                    .Where(x => x.Created >= since));

                return count > 0
                    ? [LandingHtml.Count(renderContext, "kleenestar.core:landing.organization.summary.new", count)]
                    : [];
            }
        }

        /// <summary>
        /// Everything the caller is watching.
        /// </summary>
        private sealed class WatchedSlice : LandingSlice
        {
            /// <summary>
            /// Gets the short key of the slice.
            /// </summary>
            public override string Key => "watched";

            /// <summary>
            /// Narrows the query to the objects the caller is watching.
            /// </summary>
            /// <param name="query">The query.</param>
            /// <param name="identityId">The calling identity.</param>
            /// <returns>The narrowed query.</returns>
            protected override IQuery<Model.Entities.Object> Scope(IQuery<Model.Entities.Object> query, Guid identityId)
            {
                var ids = LandingScope.GetWatchedIds(CoreHub.WatcherManager, identityId);

                return query.Where(x => ids.Contains(x.Id));
            }

            /// <summary>
            /// Notes since when an object is watched, and badges what somebody else changed
            /// recently.
            /// </summary>
            /// <param name="entries">The objects of the page.</param>
            /// <param name="identityId">The calling identity.</param>
            /// <param name="request">The request, for translating.</param>
            /// <returns>The notes by object id.</returns>
            public override IReadOnlyDictionary<Guid, LandingScopeNote> Annotate(IReadOnlyList<Model.Entities.Object> entries, Guid identityId, IRequest request)
            {
                var ids = entries.Select(x => x.Id).ToArray();
                var since = CoreHub.WatcherManager
                    .GetWatchers(new Query<Model.Entities.ObjectWatcher>()
                        .WhereEquals(x => x.IdentityId, identityId)
                        .Where(x => ids.Contains(x.ObjectId)))
                    .GroupBy(x => x.ObjectId)
                    .ToDictionary(x => x.Key, x => x.Min(w => w.Created));
                var now = DateTime.UtcNow;

                return entries.ToDictionary(x => x.Id, x => new LandingScopeNote
                (
                    since.TryGetValue(x.Id, out var moment)
                        ? I18N.Translate(request, "kleenestar.core:landing.watched.meta.since", LandingHtml.Age(moment, request))
                        : null,
                    ChangedByOthers(x, identityId, now) ? UpdatedBadge : null,
                    "info"
                ));
            }

            /// <summary>
            /// Counts the watched objects somebody else changed recently.
            /// </summary>
            /// <param name="identityId">The calling identity.</param>
            /// <param name="renderContext">The render context, for translating.</param>
            /// <returns>The summary parts.</returns>
            public override IEnumerable<string> Summarize(Guid identityId, IRenderControlContext renderContext)
            {
                return SummarizeChangedByOthers(identityId, renderContext);
            }
        }

        /// <summary>
        /// Everything another person has shared with the caller. A row names when it was shared
        /// and carries a badge when that was recent (<i>New</i>) or when the object changed since
        /// and that change is recent (<i>Updated</i>).
        /// </summary>
        private sealed class SharedSlice : LandingSlice
        {
            /// <summary>
            /// Gets the short key of the slice.
            /// </summary>
            public override string Key => "shared";

            /// <summary>
            /// Narrows the query to the objects shared with the caller.
            /// </summary>
            /// <param name="query">The query.</param>
            /// <param name="identityId">The calling identity.</param>
            /// <returns>The narrowed query.</returns>
            protected override IQuery<Model.Entities.Object> Scope(IQuery<Model.Entities.Object> query, Guid identityId)
            {
                var ids = LandingScope.GetSharedIds(CoreHub.ShareManager, identityId);

                return query.Where(x => ids.Contains(x.Id));
            }

            /// <summary>
            /// Notes on every row when it was shared with the caller, and badges what is new or
            /// has changed since.
            /// </summary>
            /// <param name="entries">The objects of the page.</param>
            /// <param name="identityId">The calling identity.</param>
            /// <param name="request">The request, for translating.</param>
            /// <returns>The notes by object id.</returns>
            public override IReadOnlyDictionary<Guid, LandingScopeNote> Annotate(IReadOnlyList<Model.Entities.Object> entries, Guid identityId, IRequest request)
            {
                return LandingScope.AnnotateShares(CoreHub.ShareManager, entries, identityId, since => I18N.Translate
                (
                    request,
                    "kleenestar.core:landing.shared.meta.since",
                    LandingHtml.Age(since, request)
                ));
            }

            /// <summary>
            /// Counts what is new and what has changed since it was shared, over the whole slice.
            /// </summary>
            /// <param name="identityId">The calling identity.</param>
            /// <param name="renderContext">The render context, for translating.</param>
            /// <returns>The summary parts.</returns>
            public override IEnumerable<string> Summarize(Guid identityId, IRenderControlContext renderContext)
            {
                var ids = LandingScope.GetSharedIds(CoreHub.ShareManager, identityId);

                if (ids.Length == 0)
                {
                    return [];
                }

                var entries = CoreHub.ObjectManager.GetObjects(LandingScope.BuildIdQuery(ids)).ToList();
                var notes = LandingScope.AnnotateShares(CoreHub.ShareManager, entries, identityId, _ => null);

                return [.. notes.Values
                    .Where(x => !string.IsNullOrWhiteSpace(x.Summary))
                    .GroupBy(x => x.Summary)
                    .OrderBy(x => x.Key, StringComparer.Ordinal)
                    .Select(x => LandingHtml.Count(renderContext, x.Key, x.Count()))];
            }
        }
    }
}
