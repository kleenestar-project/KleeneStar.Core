using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy.Rules
{
    /// <summary>
    /// Nests objects by their parent (<c>Object.ParentId</c>): a project broken down into work
    /// packages and those into subtasks.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>At the root the rule yields the objects of the table whose parent is not part of it.</item>
    /// <item>Below a class it yields the objects of that class - the bridge from the class levels
    /// of a path to its object levels. An object whose parent belongs to the same class belongs
    /// below its parent rather than beside it; a sub-object of another class is shown in its
    /// own class rather than a second time below its parent.</item>
    /// <item>Below an object it yields its sub-objects.</item>
    /// </list>
    /// A level goes one step down; with <see cref="HierarchyPathRule.Recursive"/> the sub-objects
    /// are nested all the way down within the level (below a class: those of the same class).
    /// </remarks>
    public sealed class ObjectHierarchyRule : IHierarchyRule
    {
        /// <summary>
        /// The key of the rule.
        /// </summary>
        public const string RuleKey = "objecthierarchy";

        /// <summary>
        /// Returns the key a stored path names the rule by: <see cref="RuleKey"/>.
        /// </summary>
        public string Key => RuleKey;

        /// <summary>
        /// Returns the label of the rule as an internationalization key.
        /// </summary>
        public string Label => "kleenestar.core:hierarchypath.rule.objecthierarchy.label";

        /// <summary>
        /// Returns the one-line explanation the path editor shows beside the rule, as an
        /// internationalization key.
        /// </summary>
        public string Description => "kleenestar.core:hierarchypath.rule.objecthierarchy.description";

        /// <summary>
        /// Returns the icon name of the rule.
        /// </summary>
        public string Icon => "sitemap";

        /// <summary>
        /// Returns the position of the rule in the editor.
        /// </summary>
        public int Order => 3;

        /// <summary>
        /// Returns whether the rule yields class rows.
        /// </summary>
        public bool YieldsClasses => false;

        /// <summary>
        /// Returns whether the rule yields object rows.
        /// </summary>
        public bool YieldsObjects => true;

        /// <summary>
        /// Returns whether the rule yields anything below an object row. A rule between classes
        /// does not, so the editor refuses it on a level that follows object rows only.
        /// </summary>
        public bool AppliesBelowObjects => true;

        /// <summary>
        /// Returns whether the rule follows links and therefore takes relation types and a
        /// direction. Every rule takes the recursive switch: off, a level goes one step; on, the
        /// rule nests its whole tree (a folder tree, a chain of links) within the level.
        /// </summary>
        public bool FollowsLinks => false;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ObjectHierarchyRule()
        {
        }

        /// <summary>
        /// Returns the rows the rule places directly below a row, each with the rows the rule
        /// nests below it within the same level (a folder tree, a chain of links). Every row is
        /// admitted through <see cref="HierarchyBuildContext.Admit"/>, which keeps cycles,
        /// depth and size in bounds.
        /// </summary>
        /// <param name="parent">The row of the level above, or null at the root.</param>
        /// <param name="settings">The settings of the rule in the path.</param>
        /// <param name="context">The context of the build.</param>
        /// <returns>The rows.</returns>
        public IEnumerable<HierarchyNode> Expand(HierarchyNode parent, HierarchyPathRule settings, HierarchyBuildContext context)
        {
            // a level is one step; the recursive switch unfolds the sub-objects within the level
            var deep = settings?.Recursive == true;

            if (parent is null)
            {
                return Place(null, context.ObjectsBelow(null), deep, context);
            }

            if (parent.IsClass)
            {
                var classId = parent.Class.Id;

                // the class's top: objects without a parent in the table, or whose parent is of
                // another class and therefore shown elsewhere
                var top = context.ObjectsOf(classId)
                    .Where(x => x.ParentId is not { } parentId ||
                        !context.InPopulation(parentId) ||
                        context.ResolveObjects([parentId]).GetValueOrDefault(parentId)?.ClassId != classId);

                return Place(parent, top, deep, context, classId);
            }

            return Place(parent, context.ObjectsBelow(parent.Object.Id), deep, context);
        }

        /// <summary>
        /// Builds the rows of objects, with their sub-objects nested all the way down when the
        /// whole tree is wanted.
        /// </summary>
        /// <param name="parent">The row the objects hang below, or null at the root.</param>
        /// <param name="objects">The objects.</param>
        /// <param name="deep">Whether the sub-objects are nested all the way down.</param>
        /// <param name="context">The context of the build.</param>
        /// <param name="classId">The class the sub-objects must belong to, or null for any.</param>
        /// <returns>The rows.</returns>
        private static List<HierarchyNode> Place(HierarchyNode parent, IEnumerable<ObjectEntity> objects, bool deep, HierarchyBuildContext context, Guid? classId = null)
        {
            var result = new List<HierarchyNode>();

            foreach (var @object in objects)
            {
                var node = HierarchyNode.Of(@object);

                if (!context.Admit(parent, node))
                {
                    continue;
                }

                if (deep)
                {
                    var below = context.ObjectsBelow(@object.Id).Where(x => classId is null || x.ClassId == classId);

                    node.Children.AddRange(Place(node, below, deep, context, classId));
                }

                result.Add(node);
            }

            return result;
        }
    }
}
