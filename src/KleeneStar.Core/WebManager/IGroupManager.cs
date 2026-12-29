using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Defines the contract for managing groups.
    /// </summary>
    public interface IGroupManager : IComponentManager
    {
        /// <summary>
        /// An event that fires when a group is added.
        /// </summary>
        event EventHandler<Group> GroupAdded;

        /// <summary>
        /// An event that fires when a group is updated.
        /// </summary>
        event EventHandler<Group> GroupUpdated;

        /// <summary>
        /// An event that fires when a group is removed.
        /// </summary>
        event EventHandler<Group> GroupRemoved;

        /// <summary>
        /// An event that fires when accounts were added to a group or taken out of it.
        /// </summary>
        event EventHandler<GroupMembersChange> GroupMembersChanged;

        /// <summary>
        /// Returns a group based on its id.
        /// </summary>
        Group GetGroup(Guid groupId);

        /// <summary>
        /// Returns a group based on its id parameter.
        /// </summary>
        Group GetGroup(GroupIdParameter groupId);

        /// <summary>
        /// Retrieves groups matching the query.
        /// </summary>
        IEnumerable<Group> GetGroups(IQuery<Group> query);

        /// <summary>
        /// Retrieves groups matching the query with context.
        /// </summary>
        IEnumerable<Group> GetGroups(IQuery<Group> query, IQueryContext context);

        /// <summary>
        /// Returns how many groups satisfy the supplied filter criteria without loading
        /// them - the figure behind a headline such as the landing page's team count.
        /// </summary>
        /// <param name="query">
        /// The query criteria used to filter the counted groups. Paging must be left off:
        /// a query carrying it counts the page, not the whole result.
        /// </param>
        /// <returns>The number of matching groups.</returns>
        int CountGroups(IQuery<Group> query);

        /// <summary>
        /// Adds a group.
        /// </summary>
        IGroupManager Add(Group groupEntity);

        /// <summary>
        /// Updates a group.
        /// </summary>
        IGroupManager Update(Group groupEntity);

        /// <summary>
        /// Adds accounts to a group and takes others out of it. The built-in groups whose
        /// membership is implicit have no members to change.
        /// </summary>
        /// <param name="groupId">The group.</param>
        /// <param name="add">The accounts to add, or <see langword="null"/>.</param>
        /// <param name="remove">The accounts to take out, or <see langword="null"/>.</param>
        /// <returns>What changed, or <see langword="null"/> when nothing did.</returns>
        GroupMembersChange ChangeMembers(Guid groupId, IReadOnlyCollection<Guid> add, IReadOnlyCollection<Guid> remove);

        /// <summary>
        /// Removes a group.
        /// </summary>
        IGroupManager Remove(Guid groupId);
    }
}
