using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Decides whether the workspace lists show abstract workspaces.
    /// </summary>
    /// <remarks>
    /// An abstract workspace is a base for workspaces of the same kind and holds no objects of
    /// its own, so it is no place to work in: the overview table, the tiles and the workspace
    /// dropdown leave it out. The quickfilter <see cref="AbstractFilterId"/> turns the lists
    /// over to the abstract workspaces alone. In the inheritance tree an abstract base still
    /// appears above the workspaces derived from it, because the arrangement loads the
    /// ancestors a filter hides as context rows.
    /// </remarks>
    internal static class WorkspaceListFilter
    {
        /// <summary>
        /// The id of the quickfilter that shows the abstract workspaces.
        /// </summary>
        public const string AbstractFilterId = "qf_abstract";

        /// <summary>
        /// Narrows a workspace query to the concrete workspaces, or to the abstract ones when the
        /// quickfilter <see cref="AbstractFilterId"/> is among the filters.
        /// </summary>
        /// <param name="query">The query to narrow.</param>
        /// <param name="filters">The quickfilter ids of the request.</param>
        /// <returns>The narrowed query.</returns>
        public static IQuery<Workspace> Apply(IQuery<Workspace> query, IEnumerable<string> filters)
        {
            var showAbstract = filters?.Any(x => string.Equals(x, AbstractFilterId, StringComparison.OrdinalIgnoreCase)) == true;

            return showAbstract
                ? query.Where(x => x.Abstract)
                : query.Where(x => !x.Abstract);
        }
    }
}
