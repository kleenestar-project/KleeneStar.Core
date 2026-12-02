using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// Builds the tree a hierarchy path describes over the rows of a table.
    /// </summary>
    /// <remarks>
    /// The tree is built from the top: the rules of the first level yield the root rows, the rules
    /// of every further level the rows below each row the level above produced - including the
    /// rows a rule nested within its own level, such as the folders inside a folder. A row a level
    /// finds nothing below is carried on to the next level. Then:
    /// <list type="number">
    /// <item>The filter of a level narrows the rows of that level. A refused row stays only as
    /// context of an accepted row below it.</item>
    /// <item>The table's search and quickfilters decide its matches. A row stays when it is a match
    /// or holds one below it; the objects among such ancestors are marked as context. A linked
    /// record stays with the row it hangs below, whatever the filters say, because it is
    /// attached information rather than a result.</item>
    /// <item>A match the path places nowhere is added at the end as a row of its own, so no
    /// result disappears.</item>
    /// <item>Every level is ordered: classes by name, objects in the order of the table.</item>
    /// </list>
    /// </remarks>
    public static class HierarchyPathBuilder
    {
        /// <summary>
        /// Builds the tree.
        /// </summary>
        /// <param name="definition">The path.</param>
        /// <param name="context">The classes, objects and links the rules read.</param>
        /// <param name="matches">The objects of the table that pass its filters.</param>
        /// <param name="order">Orders objects as the table does; null keeps their order.</param>
        /// <param name="resolveRule">Returns the rule of a key; null uses the rule catalog.</param>
        /// <returns>The tree, or null when the path holds no level with a known rule.</returns>
        public static HierarchyBuildResult Build
        (
            HierarchyPathDefinition definition,
            HierarchyBuildContext context,
            IEnumerable<ObjectEntity> matches,
            Func<IReadOnlyList<ObjectEntity>, IEnumerable<ObjectEntity>> order = null,
            Func<string, IHierarchyRule> resolveRule = null
        )
        {
            ArgumentNullException.ThrowIfNull(context);

            resolveRule ??= key => CoreHub.HierarchyRuleManager.Get(key);

            var levels = (definition?.Levels ?? [])
                .Select(level => new Level
                (
                    [.. (level.Rules ?? [])
                        .Select(x => (Rule: resolveRule(x.Key), Settings: x))
                        .Where(x => x.Rule is not null)],
                    WqlFilter.Compile<ObjectEntity>(level.Wql)?.Compile(),
                    WqlFilter.Compile<Class>(level.Wql)?.Compile()
                ))
                .Where(x => x.Rules.Count > 0)
                .ToList();

            if (levels.Count == 0)
            {
                return null;
            }

            var matched = (matches ?? []).Where(x => x is not null).Select(x => x.Id).ToHashSet();
            var roots = new List<HierarchyNode>();
            var refused = new HashSet<Guid>();
            IReadOnlyList<HierarchyNode> parents = [null];

            for (var index = 0; index < levels.Count; index++)
            {
                parents = Expand(levels[index], index, parents, roots, refused, context);
            }

            var classesOnly = levels.All(x => x.Rules.All(r => !r.Rule.YieldsObjects));

            foreach (var root in roots)
            {
                MarkRelevant(root, matched);
            }

            var kept = Keep(roots, matched, classesOnly, parentKept: true, attached: false);

            // a match the path does not reach is shown at the end rather than lost; one a level
            // filter refused was reached and left out on purpose
            var placed = new HashSet<Guid>(refused);
            Collect(kept, placed);

            foreach (var item in context.Population.Where(x => matched.Contains(x.Id) && !placed.Contains(x.Id)))
            {
                var node = HierarchyNode.Of(item);

                if (context.Admit(null, node))
                {
                    kept.Add(node);
                }
            }

            var rank = Rank(kept, order);

            return new HierarchyBuildResult(Sort(kept, rank), context.Truncated);
        }

        /// <summary>
        /// Expands one level below every row the level above produced.
        /// </summary>
        /// <param name="level">The level.</param>
        /// <param name="index">The index of the level.</param>
        /// <param name="parents">The rows of the level above; a single null at the root.</param>
        /// <param name="roots">The root rows, filled by the first level.</param>
        /// <param name="refused">Collects the objects a level filter refused.</param>
        /// <param name="context">The context of the build.</param>
        /// <returns>The rows this level produced and accepted, the parents of the next level.</returns>
        private static List<HierarchyNode> Expand
        (
            Level level,
            int index,
            IReadOnlyList<HierarchyNode> parents,
            List<HierarchyNode> roots,
            HashSet<Guid> refused,
            HierarchyBuildContext context
        )
        {
            var real = parents.Where(x => x is not null).ToList();

            foreach (var (rule, settings) in level.Rules)
            {
                rule.Prefetch(real, settings, context);
            }

            var produced = new List<HierarchyNode>();

            foreach (var parent in parents)
            {
                var seen = new HashSet<(bool, Guid)>((parent?.Children ?? []).Select(x => x.Key));
                var rows = new List<HierarchyNode>();

                foreach (var (rule, settings) in level.Rules)
                {
                    if (parent is { IsClass: false } && !rule.AppliesBelowObjects)
                    {
                        continue;
                    }

                    // the rules of a level are merged; a row two rules yield is shown once
                    foreach (var node in rule.Expand(parent, settings, context) ?? [])
                    {
                        if (node is not null && seen.Add(node.Key))
                        {
                            rows.Add(node);
                        }
                    }
                }

                // a row the level finds nothing below is carried on to the next level, so a class
                // without derived classes still shows its objects when an inheritance level comes
                // first; a row whose finds the filter refused was answered and is not carried
                if (rows.Count == 0)
                {
                    produced.Add(parent);

                    continue;
                }

                rows = Filter(rows, level, index, refused);

                (parent?.Children ?? roots).AddRange(rows);
                Walk(rows, x => !x.Refused, produced);
            }

            return produced;
        }

        /// <summary>
        /// Applies the filter of a level to the rows it produced, keeping a refused row only as
        /// context of an accepted row below it.
        /// </summary>
        /// <param name="rows">The rows, with the rows nested within the level.</param>
        /// <param name="level">The level.</param>
        /// <param name="index">The index of the level.</param>
        /// <param name="refused">Collects the objects the filter refused.</param>
        /// <returns>The rows that remain.</returns>
        private static List<HierarchyNode> Filter(List<HierarchyNode> rows, Level level, int index, HashSet<Guid> refused)
        {
            var result = new List<HierarchyNode>();

            foreach (var row in rows)
            {
                row.Level = index;
                row.Refused = !Accepts(level, row);

                if (row.Refused && !row.IsClass)
                {
                    refused.Add(row.Id);
                }

                var children = Filter(row.Children, level, index, refused);
                row.Children.Clear();
                row.Children.AddRange(children);

                if (!row.Refused || children.Count > 0)
                {
                    result.Add(row);
                }
            }

            return result;
        }

        /// <summary>
        /// Returns whether the filter of a level accepts a row. A filter that does not apply to
        /// the kind of row - one naming object attributes, asked of a class - accepts it.
        /// </summary>
        /// <param name="level">The level.</param>
        /// <param name="row">The row.</param>
        /// <returns>True when the row is accepted.</returns>
        private static bool Accepts(Level level, HierarchyNode row)
        {
            try
            {
                return row.IsClass
                    ? level.ClassFilter?.Invoke(row.Class) ?? true
                    : level.ObjectFilter?.Invoke(row.Object) ?? true;
            }
            catch
            {
                // a condition that cannot be asked of a row - a text operator on an empty
                // attribute - does not match, as everywhere WQL is evaluated in memory
                return false;
            }
        }

        /// <summary>
        /// Marks the rows that hold a match, themselves or below them, so a chain of links
        /// leading to a match is shown down to it.
        /// </summary>
        /// <param name="node">The row.</param>
        /// <param name="matched">The matches of the table.</param>
        /// <returns>Whether the row holds a match.</returns>
        private static bool MarkRelevant(HierarchyNode node, HashSet<Guid> matched)
        {
            var below = false;

            foreach (var child in node.Children)
            {
                below |= MarkRelevant(child, matched);
            }

            node.Relevant = below || (!node.IsClass && !node.Refused && matched.Contains(node.Id));

            return node.Relevant;
        }

        /// <summary>
        /// Keeps the rows that hold a match and the linked records hanging below kept rows, and
        /// marks the rows that are shown for context only.
        /// </summary>
        /// <param name="nodes">The rows.</param>
        /// <param name="matched">The matches of the table.</param>
        /// <param name="classesOnly">Whether the path yields classes only, which are then kept.</param>
        /// <param name="parentKept">Whether the row above is kept.</param>
        /// <param name="attached">Whether the rows lie below a kept linked record.</param>
        /// <returns>The rows that remain.</returns>
        private static List<HierarchyNode> Keep(List<HierarchyNode> nodes, HashSet<Guid> matched, bool classesOnly, bool parentKept, bool attached)
        {
            var result = new List<HierarchyNode>();

            foreach (var node in nodes)
            {
                var keep = attached
                    || node.Relevant
                    || (node.IsLink && parentKept)
                    || (classesOnly && node.IsClass);

                if (!keep)
                {
                    continue;
                }

                var below = attached || (node.IsLink && parentKept);
                var children = Keep(node.Children, matched, classesOnly, parentKept: true, attached: below);

                node.Children.Clear();
                node.Children.AddRange(children);
                node.IsContext = node.Refused || (!node.IsClass && !below && !matched.Contains(node.Id));

                result.Add(node);
            }

            return result;
        }

        /// <summary>
        /// Collects the objects the tree shows, as rows of their own or as linked records.
        /// </summary>
        /// <param name="nodes">The rows.</param>
        /// <param name="placed">The ids collected.</param>
        private static void Collect(IEnumerable<HierarchyNode> nodes, HashSet<Guid> placed)
        {
            foreach (var node in nodes)
            {
                if (!node.IsClass)
                {
                    placed.Add(node.Id);
                }

                Collect(node.Children, placed);
            }
        }

        /// <summary>
        /// Walks rows and the rows nested within them, collecting those a condition selects.
        /// </summary>
        /// <param name="nodes">The rows.</param>
        /// <param name="select">The condition.</param>
        /// <param name="into">The list collected into.</param>
        private static void Walk(IEnumerable<HierarchyNode> nodes, Func<HierarchyNode, bool> select, List<HierarchyNode> into)
        {
            foreach (var node in nodes)
            {
                if (select(node))
                {
                    into.Add(node);
                }

                Walk(node.Children, select, into);
            }
        }

        /// <summary>
        /// Ranks the objects of the tree in the order of the table, once for the whole tree.
        /// </summary>
        /// <param name="nodes">The rows.</param>
        /// <param name="order">Orders objects as the table does, or null.</param>
        /// <returns>The rank of each object.</returns>
        private static Dictionary<Guid, int> Rank(List<HierarchyNode> nodes, Func<IReadOnlyList<ObjectEntity>, IEnumerable<ObjectEntity>> order)
        {
            var all = new List<HierarchyNode>();
            Walk(nodes, x => !x.IsClass, all);

            var objects = all.Select(x => x.Object).DistinctBy(x => x.Id).ToList();
            var ordered = order is null ? objects : order(objects) ?? objects;
            var rank = new Dictionary<Guid, int>();

            foreach (var item in ordered)
            {
                rank.TryAdd(item.Id, rank.Count);
            }

            return rank;
        }

        /// <summary>
        /// Orders every level: classes first by name, then objects by their rank.
        /// </summary>
        /// <param name="nodes">The rows.</param>
        /// <param name="rank">The rank of each object.</param>
        /// <returns>The ordered rows.</returns>
        private static List<HierarchyNode> Sort(List<HierarchyNode> nodes, Dictionary<Guid, int> rank)
        {
            foreach (var node in nodes)
            {
                var children = Sort(node.Children, rank);
                node.Children.Clear();
                node.Children.AddRange(children);
            }

            return [.. nodes
                .Select((node, position) => (node, position))
                .OrderBy(x => x.node.IsClass ? 0 : 1)
                .ThenBy(x => x.node.IsClass ? x.node.Class.Name ?? string.Empty : string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x => x.node.IsClass ? 0 : rank.GetValueOrDefault(x.node.Id, int.MaxValue))
                .ThenBy(x => x.position)
                .Select(x => x.node)];
        }

        /// <summary>
        /// A level with its rules resolved and its filter compiled.
        /// </summary>
        /// <param name="Rules">The rules and their settings.</param>
        /// <param name="ObjectFilter">The filter for object rows, or null.</param>
        /// <param name="ClassFilter">The filter for class rows, or null.</param>
        private sealed record Level
        (
            List<(IHierarchyRule Rule, HierarchyPathRule Settings)> Rules,
            Func<ObjectEntity, bool> ObjectFilter,
            Func<Class, bool> ClassFilter
        );
    }

    /// <summary>
    /// The tree a hierarchy path built.
    /// </summary>
    /// <param name="Roots">The root rows, ordered.</param>
    /// <param name="Truncated">Whether the tree was cut at its size limit.</param>
    public sealed record HierarchyBuildResult(IReadOnlyList<HierarchyNode> Roots, bool Truncated);
}
