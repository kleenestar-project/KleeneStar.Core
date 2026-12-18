using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Creates workspace sections for class selection results.
    /// </summary>
    internal static class ClassWorkspaceSelection
    {
        /// <summary>
        /// Retrieves choices from the current workspace and its eligible base workspaces.
        /// </summary>
        /// <param name="query">The class query, including search and paging.</param>
        /// <param name="context">The query context used to load the classes.</param>
        /// <param name="request">The request carrying the current workspace key.</param>
        /// <param name="inheritance">Whether the selection offers base classes.</param>
        /// <returns>The grouped class choices, or an empty result for an inaccessible workspace.</returns>
        public static IQueryable<RestApiSelectionItem> Retrieve(IQuery<Class> query, IQueryContext context, IRequest request, bool inheritance = false)
        {
            var key = request.GetParameter<WorkspaceKeyParameter>()?.Value;
            var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(key);
            return Retrieve(query, context, workspace, false, inheritance).Where(x => x.Id != Guid.Empty).AsQueryable();
        }

        /// <summary>
        /// Returns workspace headings and options for the requested relationship.
        /// </summary>
        /// <param name="query">The class query to restrict.</param>
        /// <param name="context">The query context used to load classes.</param>
        /// <param name="workspace">The current workspace.</param>
        /// <param name="requireExportedClasses">Whether foreign classes must be public or protected.</param>
        /// <param name="inheritance">Whether the selection offers base classes.</param>
        /// <returns>The headings and options in display order.</returns>
        public static IReadOnlyList<RestApiSelectionItem> Retrieve(IQuery<Class> query, IQueryContext context, Workspace workspace, bool requireExportedClasses, bool inheritance = false)
        {
            return workspace is null ? [] : Create(GetClasses(query, context, workspace, requireExportedClasses, inheritance), workspace.Id);
        }

        /// <summary>
        /// Restricts eligible classes to the current workspace and the readable base workspaces
        /// that reach it (<see cref="WorkspaceInheritance.Reaches"/>).
        /// </summary>
        /// <param name="query">The class query to restrict.</param>
        /// <param name="context">The query context used to load classes.</param>
        /// <param name="workspace">The current workspace.</param>
        /// <param name="requireExportedClasses">Whether foreign classes must be public or protected.</param>
        /// <param name="inheritance">Whether the selection offers base classes.</param>
        /// <returns>The eligible classes.</returns>
        public static IEnumerable<Class> GetClasses(IQuery<Class> query, IQueryContext context, Workspace workspace, bool requireExportedClasses, bool inheritance = false)
        {
            if (workspace is null || !ContentVisibility.MayRead(workspace.Id))
            {
                return [];
            }

            // a base chain ends at the first workspace it cannot pass, while the parent and
            // allowed-children choices skip such a workspace and go on with its ancestors
            var sources = inheritance ? ClassInheritance.Sources(workspace) : null;
            var allowed = (sources?.Keys ?? ClassInheritance.Ancestors(workspace)).Where(ContentVisibility.MayRead).ToList();
            var workspaceId = workspace.Id;
            query = query.Where(x => allowed.Contains(x.WorkspaceId));
            if (inheritance)
            {
                var shared = sources.Where(x => x.Value).Select(x => x.Key).ToList();
                var visible = Enum.GetValues<AccessModifier>().Where(x => ClassInheritance.Reaches(x, true)).ToList();
                query = query.Where(x => !x.Sealed && (x.AccessModifier == AccessModifier.Public
                    || (shared.Contains(x.WorkspaceId) && visible.Contains(x.AccessModifier))));
            }
            else if (requireExportedClasses)
            {
                query = query.Where(x => x.WorkspaceId == workspaceId
                    || x.AccessModifier == AccessModifier.Public || x.AccessModifier == AccessModifier.Protected);
            }

            return CoreHub.ClassManager.GetClasses(query.OrderByDesc(x => x.WorkspaceId == workspaceId), context);
        }

        /// <summary>
        /// Groups classes by readable workspace and puts a heading before each group.
        /// </summary>
        /// <param name="classes">The eligible classes with their workspaces loaded.</param>
        /// <param name="workspaceId">The current workspace, whose group appears first.</param>
        /// <returns>The headings and selectable classes in display order.</returns>
        private static IReadOnlyList<RestApiSelectionItem> Create(IEnumerable<Class> classes, Guid workspaceId)
        {
            var groups = classes
                .Where(x => x.Workspace is not null)
                .GroupBy(x => new { x.WorkspaceId, x.Workspace.Name, x.Workspace.Key })
                .OrderByDescending(x => x.Key.WorkspaceId == workspaceId)
                .ThenBy(x => x.Key.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x => x.Key.Key, StringComparer.OrdinalIgnoreCase);
            var items = new List<RestApiSelectionItem>();

            foreach (var group in groups)
            {
                // headings have no selectable class identifier
                items.Add(new RestApiSelectionItem { Id = Guid.Empty, Text = $"{group.Key.Name} ({group.Key.Key})" });
                items.AddRange(group.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
                    .Select(x => new RestApiSelectionItem
                    {
                        Id = x.Id,
                        Text = x.Name,
                        Color = TypeColorSelection.Primary.ToClass()
                    }));
            }

            return items;
        }
    }
}
