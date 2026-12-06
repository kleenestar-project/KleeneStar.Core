using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Defines the contract for managing the hierarchy paths the users defined themselves: chains
    /// of levels that show the flat result of a table as a tree, offered in the quickhierarchy
    /// chip of one view.
    /// </summary>
    public interface IHierarchyPathManager : IComponentManager
    {
        /// <summary>
        /// An event that fires when a path is added.
        /// </summary>
        event EventHandler<HierarchyPath> HierarchyPathAdded;

        /// <summary>
        /// An event that fires when a path is updated.
        /// </summary>
        event EventHandler<HierarchyPath> HierarchyPathUpdated;

        /// <summary>
        /// An event that fires when a path is removed.
        /// </summary>
        event EventHandler<HierarchyPath> HierarchyPathRemoved;

        /// <summary>
        /// Returns a path based on its id.
        /// </summary>
        /// <param name="pathId">The id of the path.</param>
        /// <returns>The path, or null when no such path is stored.</returns>
        HierarchyPath GetHierarchyPath(Guid pathId);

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
        IEnumerable<HierarchyPath> GetVisibleHierarchyPaths(string viewKey, string contextKey, Guid identityId);

        /// <summary>
        /// Adds a path.
        /// </summary>
        /// <param name="path">The path to add. Cannot be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        IHierarchyPathManager Add(HierarchyPath path);

        /// <summary>
        /// Updates a path.
        /// </summary>
        /// <param name="path">The path to update. Cannot be null.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        IHierarchyPathManager Update(HierarchyPath path);

        /// <summary>
        /// Removes a path. A path that does not exist is ignored.
        /// </summary>
        /// <param name="pathId">The id of the path to remove.</param>
        /// <returns>The current instance to allow for method chaining.</returns>
        IHierarchyPathManager Remove(Guid pathId);

        /// <summary>
        /// Assigns every path stored for a workspace or an insight alone to the first tab of it
        /// that offers paths, since a path belongs to the tab it was defined in.
        /// </summary>
        /// <returns>The number of paths assigned.</returns>
        int AssignToTabs();

        /// <summary>
        /// Moves a path one place up or down among the paths its owner keeps for the same view
        /// and context, the order the managing list and every quickbar show them in.
        /// </summary>
        /// <param name="pathId">The id of the path to move.</param>
        /// <param name="up">True to move it towards the start, false towards the end.</param>
        /// <returns>True if the path moved; false if it does not exist or already stands at that end.</returns>
        bool Move(Guid pathId, bool up);
    }
}
