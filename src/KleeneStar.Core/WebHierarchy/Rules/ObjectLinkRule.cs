using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy.Rules
{
    /// <summary>
    /// Nests objects along their directed links (<c>ObjectRelation</c>) of chosen relation types:
    /// what an object blocks, the test reports it references, the change that replaces it.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>Below an object the rule yields the objects it links to - or, for the incoming
    /// direction, those linking to it - and, when recursive, their links in turn, so a
    /// dependency chain unfolds within one level.</item>
    /// <item>Below a class it yields the objects of that class holding such a link, each with its
    /// linked objects below.</item>
    /// <item>At the root it yields the heads of the chains among the objects of the table: those
    /// holding a link without being reached by one. Objects that only reach each other in a ring
    /// all count as heads, so none disappears.</item>
    /// </list>
    /// A linked object may lie outside the table - another kind, another workspace - and is read
    /// through the object manager, so the caller sees only what they may read.
    /// </remarks>
    public sealed class ObjectLinkRule : IHierarchyRule
    {
        /// <summary>
        /// The key of the rule.
        /// </summary>
        public const string RuleKey = "objectlink";

        /// <summary>
        /// Returns the key a stored path names the rule by: <see cref="RuleKey"/>.
        /// </summary>
        public string Key => RuleKey;

        /// <summary>
        /// Returns the label of the rule as an internationalization key.
        /// </summary>
        public string Label => "kleenestar.core:hierarchypath.rule.objectlink.label";

        /// <summary>
        /// Returns the one-line explanation the path editor shows beside the rule, as an
        /// internationalization key.
        /// </summary>
        public string Description => "kleenestar.core:hierarchypath.rule.objectlink.description";

        /// <summary>
        /// Returns the icon name of the rule.
        /// </summary>
        public string Icon => "link";

        /// <summary>
        /// Returns the position of the rule in the editor.
        /// </summary>
        public int Order => 4;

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
        public bool FollowsLinks => true;

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public ObjectLinkRule()
        {
        }

        /// <summary>
        /// Loads in one go what <see cref="Expand"/> will ask for the parents of a level, so a
        /// level of a hundred rows costs one read rather than a hundred. The default loads
        /// nothing.
        /// </summary>
        /// <param name="parents">The rows the level is expanded below; empty at the root.</param>
        /// <param name="settings">The settings of the rule in the path.</param>
        /// <param name="context">The context of the build.</param>
        public void Prefetch(IReadOnlyList<HierarchyNode> parents, HierarchyPathRule settings, HierarchyBuildContext context)
        {
            var incoming = settings?.IsIncoming == true;

            // at the root and below classes the links of the table's own objects are asked for
            var ids = parents.Count == 0 || parents.Any(x => x is null || x.IsClass)
                ? context.Population.Select(x => x.Id)
                : [];

            context.PrefetchLinks(ids.Concat(parents.Where(x => x is { IsClass: false }).Select(x => x.Object.Id)), incoming);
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
            var types = settings?.RelationTypes ?? [];
            var incoming = settings?.IsIncoming == true;
            var recursive = settings?.Recursive == true;

            if (parent is { IsClass: false })
            {
                return Follow(parent, types, incoming, recursive, context);
            }

            var candidates = parent is null
                ? context.Population
                : context.ObjectsOf(parent.Class.Id);

            var holders = candidates
                .Where(x => context.LinkedIds(x.Id, types, incoming).Any())
                .ToList();

            if (parent is null)
            {
                // a chain is shown from its head, not again from every member
                var reached = holders
                    .SelectMany(x => context.LinkedIds(x.Id, types, incoming))
                    .ToHashSet();
                var heads = holders.Where(x => !reached.Contains(x.Id)).ToList();

                holders = heads.Count > 0 ? heads : holders;
            }

            var result = new List<HierarchyNode>();

            foreach (var holder in holders)
            {
                var node = HierarchyNode.Of(holder);

                if (!context.Admit(parent, node))
                {
                    continue;
                }

                node.Children.AddRange(Follow(node, types, incoming, recursive, context));
                result.Add(node);
            }

            return result;
        }

        /// <summary>
        /// Returns the rows of the objects linked with an object and, when recursive, nests their
        /// links in turn, one hop at a time so each hop costs one read.
        /// </summary>
        /// <param name="origin">The row the links start from.</param>
        /// <param name="types">The relation types to follow.</param>
        /// <param name="incoming">Whether the links are followed backwards.</param>
        /// <param name="recursive">Whether the chain is followed beyond the first hop.</param>
        /// <param name="context">The context of the build.</param>
        /// <returns>The rows directly below the origin.</returns>
        private static List<HierarchyNode> Follow
        (
            HierarchyNode origin,
            IReadOnlyCollection<string> types,
            bool incoming,
            bool recursive,
            HierarchyBuildContext context
        )
        {
            var first = new List<HierarchyNode>();
            var frontier = new List<HierarchyNode> { origin };

            while (frontier.Count > 0)
            {
                context.PrefetchLinks(frontier.Select(x => x.Object.Id), incoming);

                var linked = frontier.ToDictionary(x => x, x => context.LinkedIds(x.Object.Id, types, incoming).ToList());
                var objects = context.ResolveObjects(linked.Values.SelectMany(x => x));
                var next = new List<HierarchyNode>();

                foreach (var (from, ids) in linked)
                {
                    foreach (var id in ids)
                    {
                        if (!objects.TryGetValue(id, out ObjectEntity target))
                        {
                            continue;
                        }

                        var node = HierarchyNode.Of(target, link: true);

                        if (!context.Admit(from, node))
                        {
                            continue;
                        }

                        if (ReferenceEquals(from, origin))
                        {
                            first.Add(node);
                        }
                        else
                        {
                            from.Children.Add(node);
                        }

                        next.Add(node);
                    }
                }

                frontier = recursive ? next : [];
            }

            return first;
        }
    }
}
