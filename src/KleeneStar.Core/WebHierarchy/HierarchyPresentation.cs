using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// What the presentations of a hierarchy path share - the table and the list of a view: the
    /// classes a path may show and the text of a group row.
    /// </summary>
    public static class HierarchyPresentation
    {
        /// <summary>
        /// Returns the classes a hierarchy path may show as rows: the classes of the kind in the
        /// workspace and those of the listed objects, with the classes they are filed in and
        /// derive from, so the structure above them is complete.
        /// </summary>
        /// <param name="workspaceId">The workspace of the view, or null for a view across workspaces.</param>
        /// <param name="kind">The object kind of the view.</param>
        /// <param name="population">The objects of the view.</param>
        /// <returns>The classes.</returns>
        public static IReadOnlyList<Class> Classes(Guid? workspaceId, string kind, IEnumerable<ObjectEntity> population)
        {
            var classes = new Dictionary<Guid, Class>();

            if (workspaceId is { } id)
            {
                var query = new WebExpress.WebIndex.Queries.Query<Class>()
                    .WhereEquals(x => x.WorkspaceId, id)
                    .WhereEquals(x => x.Kind, kind);

                foreach (var item in CoreHub.ClassManager.GetClasses(query))
                {
                    classes.TryAdd(item.Id, item);
                }
            }

            var pending = new Queue<Guid>(population.Select(x => x.ClassId).Concat(classes.Keys).Distinct());
            var seen = new HashSet<Guid>();

            // the folders and bases above a class belong to its structure, whatever kind they are
            while (pending.Count > 0)
            {
                var current = pending.Dequeue();

                if (current == Guid.Empty || !seen.Add(current))
                {
                    continue;
                }

                if (!classes.TryGetValue(current, out var item))
                {
                    item = CoreHub.ClassManager.GetClass(current);

                    if (item is null)
                    {
                        continue;
                    }

                    classes[current] = item;
                }

                if (item.ParentId is { } parentId)
                {
                    pending.Enqueue(parentId);
                }

                if (item.InheritedId is { } baseId)
                {
                    pending.Enqueue(baseId);
                }
            }

            return [.. classes.Values];
        }

        /// <summary>
        /// Returns the text of a group row: the column it groups by, the value its objects share
        /// and their number (<c>Status: Open (3)</c>), so nested groups of different columns
        /// are told apart and a group is kept apart from the records.
        /// </summary>
        /// <param name="node">The group row.</param>
        /// <param name="columnLabel">The label of the column the group groups by, or null to name it by its id.</param>
        /// <param name="request">The request, which localizes the empty value.</param>
        /// <returns>The text.</returns>
        public static string GroupText(HierarchyNode node, string columnLabel, IRequest request)
        {
            var label = node.Group.IsEmpty
                ? I18N.Translate(request, "kleenestar.core:hierarchypath.group.empty")
                : node.Group.Label;
            var title = string.IsNullOrWhiteSpace(columnLabel) ? node.Group.Field : columnLabel;

            return $"{title}: {label} ({CountObjects(node)})";
        }

        /// <summary>
        /// Counts the objects a group holds directly or in the groups nested inside it, not the
        /// rows hanging below those objects.
        /// </summary>
        /// <param name="node">The group row.</param>
        /// <returns>The number of objects.</returns>
        public static int CountObjects(HierarchyNode node)
        {
            return node.Children.Sum(x => x.IsGroup ? CountObjects(x) : x.IsObject ? 1 : 0);
        }
    }
}
