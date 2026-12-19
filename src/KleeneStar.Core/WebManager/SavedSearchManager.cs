using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Core.WebPermissions;
using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Manages per-identity saved searches, including adding, retrieving, updating, and
    /// removing, as well as the quiet "record use" and "set favorite" mutations.
    /// </summary>
    /// <remarks>
    /// The class owns the user-facing notifications for create/update/delete; endpoints must
    /// not also notify. The recency and favorite mutations are deliberately quiet because
    /// they fire on every search run / toggle.
    /// </remarks>
    public sealed class SavedSearchManager : ISavedSearchManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <inheritdoc/>
        public event EventHandler<SavedSearch> SavedSearchAdded;

        /// <inheritdoc/>
        public event EventHandler<SavedSearch> SavedSearchUpdated;

        /// <inheritdoc/>
        public event EventHandler<SavedSearch> SavedSearchRemoved;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The reference to the context of the host.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via Reflection.")]
        private SavedSearchManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <inheritdoc/>
        public SavedSearch GetSavedSearch(Guid savedSearchId)
        {
            var query = new Query<SavedSearch>()
                .Where(x => x.Id == savedSearchId)
                .WithPaging(0, 1);

            return ModelHub.GetSavedSearches(query)
                .FirstOrDefault();
        }

        /// <inheritdoc/>
        public SavedSearch GetSavedSearch(SavedSearchIdParameter savedSearchId)
        {
            var guid = Guid.TryParse(savedSearchId?.Value, out var id) ? id : Guid.Empty;

            return GetSavedSearch(guid);
        }

        /// <inheritdoc/>
        public IEnumerable<SavedSearch> GetSavedSearches(IQuery<SavedSearch> query)
        {
            return ModelHub.GetSavedSearches(query);
        }

        /// <inheritdoc/>
        public IEnumerable<SavedSearch> GetSavedSearches(IQuery<SavedSearch> query, IQueryContext context)
        {
            return ModelHub.GetSavedSearches(query, context as KleeneStarDbContext);
        }

        /// <inheritdoc/>
        public IReadOnlyList<SavedSearch> GetForOwner(Guid ownerId)
        {
            return [.. ModelHub.GetSavedSearches(new Query<SavedSearch>())
                .Where(x => x.OwnerId == ownerId && x.State == SavedSearchState.Active)
                .OrderByDescending(x => x.Favorite)
                .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)];
        }

        /// <inheritdoc/>
        public IReadOnlyList<SavedSearch> GetRecent(Guid ownerId, int count)
        {
            return [.. ModelHub.GetSavedSearches(new Query<SavedSearch>())
                .Where(x => x.OwnerId == ownerId && x.State == SavedSearchState.Active)
                .OrderByDescending(x => x.LastUsed)
                .Take(Math.Max(0, count))];
        }

        /// <summary>
        /// Returns the ids of the saved searches of others an identity may see and run: the
        /// active ones whose view or edit list names the account or one of its groups.
        /// </summary>
        /// <remarks>
        /// The share lists are JSON columns, so it is matched in memory over the active saved
        /// searches that carry one; there are few of them per installation.
        /// </remarks>
        /// <param name="identityId">The identity the searches are shared with.</param>
        /// <returns>The ids; empty for nobody.</returns>
        public IReadOnlySet<Guid> GetSharedIds(Guid identityId)
        {
            var ids = new HashSet<Guid>();

            if (identityId == Guid.Empty)
            {
                return ids;
            }

            var principals = ShareRecipients.Principals(identityId);

            ids.UnionWith(ModelHub.GetSavedSearches(new Query<SavedSearch>().Where(x => x.State == SavedSearchState.Active && x.OwnerId != identityId))
                .Where(x => ShareRecipients.MayView(x.SharedWith, x.SharedEditWith, principals))
                .Select(x => x.Id));

            return ids;
        }

        /// <summary>
        /// Returns the active saved searches other identities shared with the given one through
        /// their view or edit list, ordered by name. The identity's own saved searches are not among them.
        /// </summary>
        /// <param name="identityId">The identity the searches are shared with.</param>
        /// <returns>The shared saved searches; empty for nobody.</returns>
        public IReadOnlyList<SavedSearch> GetSharedWith(Guid identityId)
        {
            var ids = GetSharedIds(identityId).ToList();

            if (ids.Count == 0)
            {
                return [];
            }

            return [.. ModelHub.GetSavedSearches(new Query<SavedSearch>().Where(x => ids.Contains(x.Id)))
                .Where(x => x.OwnerId != identityId && x.State == SavedSearchState.Active)
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Determines whether an identity may act on a saved search: the owner may do
        /// everything, anybody else needs a place on its share lists - the edit list to change
        /// it, either list to see and run it. Deleting it and changing its share lists stay with
        /// the owner; a saved search knows no grants. A deleted saved search is refused to
        /// everybody.
        /// </summary>
        /// <param name="savedSearch">The saved search.</param>
        /// <param name="identityId">The identity acting; <see cref="Guid.Empty"/> is nobody and is refused.</param>
        /// <param name="permission">The saved-search permission the action needs.</param>
        /// <returns><see langword="true"/> when the action may proceed.</returns>
        public bool IsGranted(SavedSearch savedSearch, Guid identityId, Type permission)
        {
            if (savedSearch is null || identityId == Guid.Empty || savedSearch.State != SavedSearchState.Active)
            {
                return false;
            }

            if (savedSearch.OwnerId == identityId)
            {
                return true;
            }

            var principals = ShareRecipients.Principals(identityId);

            // the view list carries reading, the edit list changing and therefore reading too;
            // nothing else is shared
            if (permission == typeof(SavedSearchReadPermission))
            {
                return ShareRecipients.MayView(savedSearch.SharedWith, savedSearch.SharedEditWith, principals);
            }

            return permission == typeof(SavedSearchUpdatePermission)
                && ShareRecipients.MayEdit(savedSearch.SharedEditWith, principals);
        }

        /// <inheritdoc/>
        public ISavedSearchManager Add(SavedSearch savedSearch)
        {
            ArgumentNullException.ThrowIfNull(savedSearch);

            ModelHub.Add(savedSearch);

            SavedSearchAdded?.Invoke(this, savedSearch);

            CoreHub.AddNotification("kleenestar.core:notification.title.created", "kleenestar.core:notification.savedsearch.created", savedSearch);

            return this;
        }

        /// <inheritdoc/>
        public ISavedSearchManager Update(SavedSearch savedSearch)
        {
            ArgumentNullException.ThrowIfNull(savedSearch);

            savedSearch.Updated = DateTime.UtcNow;
            ModelHub.Update(savedSearch);

            SavedSearchUpdated?.Invoke(this, savedSearch);

            CoreHub.AddNotification("kleenestar.core:notification.title.updated", "kleenestar.core:notification.savedsearch.updated", savedSearch);

            return this;
        }

        /// <inheritdoc/>
        public ISavedSearchManager Remove(Guid savedSearchId)
        {
            var savedSearch = GetSavedSearch(savedSearchId);

            if (savedSearch is not null)
            {
                // Soft-delete: flip the state to Deleted (every read path filters on Active)
                // rather than hard-removing the row, mirroring the comment soft-delete.
                savedSearch.State = SavedSearchState.Deleted;
                savedSearch.Updated = DateTime.UtcNow;
                ModelHub.Update(savedSearch);
                SavedSearchRemoved?.Invoke(this, savedSearch);

                CoreHub.AddRemovalNotification("kleenestar.core:notification.title.deleted", "kleenestar.core:notification.savedsearch.deleted", savedSearch);
            }

            return this;
        }

        /// <inheritdoc/>
        public SavedSearch RecordUse(Guid savedSearchId)
        {
            var savedSearch = GetSavedSearch(savedSearchId);

            if (savedSearch is null)
            {
                return null;
            }

            savedSearch.LastUsed = DateTime.UtcNow;
            ModelHub.Update(savedSearch);

            SavedSearchUpdated?.Invoke(this, savedSearch);

            return savedSearch;
        }

        /// <inheritdoc/>
        public SavedSearch SetFavorite(Guid savedSearchId, bool favorite)
        {
            var savedSearch = GetSavedSearch(savedSearchId);

            if (savedSearch is null)
            {
                return null;
            }

            savedSearch.Favorite = favorite;
            savedSearch.Updated = DateTime.UtcNow;
            ModelHub.Update(savedSearch);

            SavedSearchUpdated?.Invoke(this, savedSearch);

            return savedSearch;
        }

        /// <inheritdoc/>
        public SavedSearch SetColumns(Guid savedSearchId, string columns)
        {
            var savedSearch = GetSavedSearch(savedSearchId);

            if (savedSearch is null)
            {
                return null;
            }

            savedSearch.Columns = string.IsNullOrWhiteSpace(columns) ? null : columns;
            savedSearch.Updated = DateTime.UtcNow;
            ModelHub.Update(savedSearch);

            SavedSearchUpdated?.Invoke(this, savedSearch);

            return savedSearch;
        }

        /// <summary>
        /// Release of unmanaged resources reserved during use.
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
