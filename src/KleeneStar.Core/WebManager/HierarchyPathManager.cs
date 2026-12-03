using KleeneStar.Core.WebHierarchy;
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
    /// Manages the hierarchy paths the users defined themselves.
    /// </summary>
    /// <remarks>
    /// A path is a personal view setting like a user-defined quickfilter, so it is kept the same
    /// way: per view and context, owned by one identity, optionally shared.
    /// </remarks>
    public sealed class HierarchyPathManager : IHierarchyPathManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>
        /// An event that fires when a path is added.
        /// </summary>
        public event EventHandler<HierarchyPath> HierarchyPathAdded;

        /// <summary>
        /// An event that fires when a path is updated.
        /// </summary>
        public event EventHandler<HierarchyPath> HierarchyPathUpdated;

        /// <summary>
        /// An event that fires when a path is removed.
        /// </summary>
        public event EventHandler<HierarchyPath> HierarchyPathRemoved;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The reference to the context of the host.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via Reflection.")]
        private HierarchyPathManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <summary>
        /// Returns a path based on its id.
        /// </summary>
        /// <param name="pathId">The id of the path.</param>
        /// <returns>The path, or null when no such path is stored.</returns>
        public HierarchyPath GetHierarchyPath(Guid pathId)
        {
            var query = new Query<HierarchyPath>()
                .WhereEquals(x => x.Id, pathId)
                .WithPaging(0, 1);

            return ModelHub.GetHierarchyPaths(query)
                .FirstOrDefault();
        }

        /// <summary>
        /// Returns the paths offered in the chip of a view, in the order they are shown.
        /// </summary>
        /// <remarks>
        /// A path is offered to the identity that created it, and to everyone once it is shared.
        /// </remarks>
        /// <param name="viewKey">The view whose chip is being filled.</param>
        /// <param name="contextKey">
        /// The context that narrows the view, or null for a view that exists only once.
        /// </param>
        /// <param name="identityId">The identity the chip is rendered for.</param>
        /// <returns>The paths to offer, ordered by their ordinal and then by name.</returns>
        public IEnumerable<HierarchyPath> GetVisibleHierarchyPaths(string viewKey, string contextKey, Guid identityId)
        {
            if (string.IsNullOrWhiteSpace(viewKey))
            {
                return [];
            }

            var query = new Query<HierarchyPath>()
                .WhereEquals(x => x.ViewKey, viewKey);
            var principals = HierarchyPathSupport.Principals(identityId);

            // the context is compared after materialization rather than in the query, because a
            // global view stores null here and an equality filter would not match it
            return [.. ModelHub.GetHierarchyPaths(query)
                .Where(x => string.Equals(x.ContextKey ?? string.Empty, contextKey ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                .Where(x => HierarchyPathSupport.IsVisibleTo(x, identityId, principals))
                .OrderBy(x => x.Ordinal)
                .ThenBy(x => x.Name)];
        }

        /// <summary>
        /// Adds a path.
        /// </summary>
        /// <param name="path">The path to add. Cannot be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        public IHierarchyPathManager Add(HierarchyPath path)
        {
            ArgumentNullException.ThrowIfNull(path);

            // a new path is listed after those its owner already keeps for the view
            if (path.Ordinal == 0)
            {
                path.Ordinal = Siblings(path).Select(x => x.Ordinal + 1).DefaultIfEmpty(0).Max();
            }

            ModelHub.Add(path);

            HierarchyPathAdded?.Invoke(this, path);

            CoreHub.AddNotification("kleenestar.core:notification.title.created", "kleenestar.core:notification.hierarchypath.created", path);

            return this;
        }

        /// <summary>
        /// Updates a path.
        /// </summary>
        /// <param name="path">The path to update. Cannot be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        public IHierarchyPathManager Update(HierarchyPath path)
        {
            ArgumentNullException.ThrowIfNull(path);

            path.Updated = DateTime.UtcNow;

            ModelHub.Update(path);

            HierarchyPathUpdated?.Invoke(this, path);

            CoreHub.AddNotification("kleenestar.core:notification.title.updated", "kleenestar.core:notification.hierarchypath.updated", path);

            return this;
        }

        /// <summary>
        /// Removes a path. A path that does not exist is ignored.
        /// </summary>
        /// <param name="pathId">The id of the path to remove.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        public IHierarchyPathManager Remove(Guid pathId)
        {
            var path = GetHierarchyPath(pathId);

            if (path is not null)
            {
                ModelHub.Remove(path);
                HierarchyPathRemoved?.Invoke(this, path);
            }

            return this;
        }

        /// <summary>
        /// Release of unmanaged resources reserved during use.
        /// </summary>
        /// <summary>
        /// Moves a path one place up or down among the paths its owner keeps for the same view
        /// and context, the order the managing list and every quickbar show them in.
        /// </summary>
        /// <param name="pathId">The id of the path to move.</param>
        /// <param name="up">True to move it towards the start, false towards the end.</param>
        /// <returns>True if the path moved; false if it does not exist or already stands at that end.</returns>
        public bool Move(Guid pathId, bool up)
        {
            var path = GetHierarchyPath(pathId);

            if (path is null)
            {
                return false;
            }

            var siblings = Siblings(path);
            var index = siblings.FindIndex(x => x.Id == pathId);
            var target = up ? index - 1 : index + 1;

            if (index < 0 || target < 0 || target >= siblings.Count)
            {
                return false;
            }

            (siblings[index], siblings[target]) = (siblings[target], siblings[index]);

            // the positions are numbered anew, since paths created before any move share one
            for (var i = 0; i < siblings.Count; i++)
            {
                if (siblings[i].Ordinal != i)
                {
                    siblings[i].Ordinal = i;
                    ModelHub.Update(siblings[i]);
                    HierarchyPathUpdated?.Invoke(this, siblings[i]);
                }
            }

            return true;
        }

        /// <summary>
        /// Returns the paths the owner of a path keeps for its view and context, the path itself
        /// included, in their order.
        /// </summary>
        /// <param name="path">The path.</param>
        /// <returns>The paths, ordered by position and name.</returns>
        private static List<HierarchyPath> Siblings(HierarchyPath path)
        {
            var query = new Query<HierarchyPath>()
                .WhereEquals(x => x.ViewKey, path.ViewKey)
                .WhereEquals(x => x.OwnerId, path.OwnerId);

            // the context is compared after materialization: a global view stores null
            return [.. ModelHub.GetHierarchyPaths(query)
                .Where(x => string.Equals(x.ContextKey ?? string.Empty, path.ContextKey ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Ordinal)
                .ThenBy(x => x.Name)];
        }

        /// <summary>
        /// Releases all resources used by the manager.
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
