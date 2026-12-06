using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Builds the shared hierarchy for class overviews.
    /// </summary>
    internal static class ClassForest
    {
        /// <summary>
        /// Builds a forest from the visible classes using their explicit parent references.
        /// </summary>
        /// <param name="classes">The matching classes, ordered within each level.</param>
        /// <returns>The top-level nodes in display order.</returns>
        public static List<ClassNode> Build(IReadOnlyList<Class> classes)
        {
            var present = classes.Select(x => x.Id).ToHashSet();
            var children = classes.ToLookup(x => x.ParentId);
            var roots = new List<ClassNode>();
            var visited = new HashSet<Guid>();

            /// <summary>
            /// Adds a branch if its class has not already been placed in the forest.
            /// </summary>
            /// <param name="item">The class to visit.</param>
            /// <param name="level">The list that receives the new node.</param>
            void AddBranch(Class item, List<ClassNode> level)
            {
                if (!visited.Add(item.Id))
                {
                    return;
                }

                var node = new ClassNode(item);
                level.Add(node);
                foreach (var child in children[item.Id])
                {
                    AddBranch(child, node.Children);
                }
            }

            foreach (var item in classes.Where(x => x.ParentId is not Guid parent || parent == Guid.Empty || !present.Contains(parent)))
            {
                AddBranch(item, roots);
            }

            // cycles have no natural root
            foreach (var item in classes)
            {
                AddBranch(item, roots);
            }

            return roots;
        }
    }

    /// <summary>
    /// Represents a class and its visible children.
    /// </summary>
    /// <param name="Class">The class represented by the node.</param>
    internal sealed record ClassNode(Class Class)
    {
        /// <summary>
        /// Gets the nested class nodes.
        /// </summary>
        public List<ClassNode> Children { get; } = [];
    }
}
