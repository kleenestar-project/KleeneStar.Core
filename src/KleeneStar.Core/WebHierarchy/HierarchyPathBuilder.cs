using KleeneStar.Core.WebQuickfilter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// Builds the tree a hierarchy path describes over the rows of a table.
    /// </summary>
    /// <remarks>
    /// Every folder of the path builds a tree of its own. A path of one folder shows that tree as
    /// the table; with several, each folder that holds a row becomes a row at the top, named as the
    /// folder, in the order of the path, holding its tree. A match no folder places is added at the
    /// end, outside the folders.
    ///
    /// The tree of a folder is built from the top: the rules of the first level yield the root rows, the rules
    /// of every further level the rows below each row the level above produced - including the
    /// rows a rule nested within its own level, such as the folders inside a folder. A row a level
    /// finds nothing below is carried on to the next level. Then:
    /// <list type="number">
    /// <item>The filter of a level narrows the rows of that level. A refused row stays only as
    /// context of an accepted row below it.</item>
    /// <item>The groupings of a level arrange the object rows the level placed below a row into
    /// a group row per value of their column, nested in the order of the entries. A level of
    /// groupings alone groups the objects in reach: the table's objects at the root, the objects
    /// of a class below it. A group row is structure and never a parent of the next level.</item>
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

            var folders = (definition?.Folders ?? [])
                .Where(x => x is not null)
                .Select((folder, index) => (Folder: folder, Index: index, Levels: Resolve(folder, resolveRule)))
                .Where(x => x.Levels.Count > 0)
                .ToList();

            if (folders.Count == 0)
            {
                return null;
            }

            var matched = (matches ?? []).Where(x => x is not null).Select(x => x.Id).ToHashSet();
            var kept = new List<HierarchyNode>();
            var placed = new HashSet<Guid>();

            if (folders.Count == 1)
            {
                kept.AddRange(Grow(folders[0].Levels, matched, placed, context));
            }
            else
            {
                foreach (var (folder, index, levels) in folders)
                {
                    var rows = Grow(levels, matched, placed, context);
                    var node = HierarchyNode.Of(new HierarchyFolder(FolderId(index, folder.Name), folder.Name, index));

                    // a folder that holds nothing for the table's filters is left out, like a class
                    if (rows.Count == 0 || !context.Admit(null, node))
                    {
                        continue;
                    }

                    foreach (var row in rows)
                    {
                        row.Replace(node);
                    }

                    node.Children.AddRange(rows);
                    kept.Add(node);
                }
            }

            // only matches eligible for a folder can be shown outside its tree
            foreach (var item in context.Population.Where(x => matched.Contains(x.Id) && !placed.Contains(x.Id)))
            {
                var node = HierarchyNode.Of(item);

                if (folders.Any(folder => Accepts(folder.Levels[0], node)) && context.Admit(null, node))
                {
                    kept.Add(node);
                }
            }

            var rank = Rank(kept, order);

            return new HierarchyBuildResult(Sort(kept, rank), context.Truncated);
        }

        /// <summary>
        /// Resolves the levels of a folder: its rules through the catalog, its groupings, and
        /// the filter of the folder, compiled once and applied at every level. A level without a
        /// known rule or a grouping is left out.
        /// </summary>
        /// <param name="folder">The folder.</param>
        /// <param name="resolveRule">Returns the rule of a key.</param>
        /// <returns>The levels.</returns>
        private static List<Level> Resolve(HierarchyPathFolder folder, Func<string, IHierarchyRule> resolveRule)
        {
            var objectFilter = WqlFilter.Compile<ObjectEntity>(folder.Wql)?.Compile();
            var classFilter = WqlFilter.Compile<Class>(folder.Wql)?.Compile();

            List<Level> levels = [.. (folder.Levels ?? [])
                .Where(level => level is not null)
                .Select(level => new Level
                (
                    [.. (level.Rules ?? [])
                        .Where(x => x is not null && !x.IsGroup)
                        .Select(x => (Rule: resolveRule(x.Key), Settings: x))
                        .Where(x => x.Rule is not null)],
                    [.. (level.Rules ?? []).Where(x => x is not null && x.IsGroup && !string.IsNullOrWhiteSpace(x.Field))],
                    objectFilter,
                    classFilter
                ))
                .Where(x => x.Rules.Count > 0 || x.Groups.Count > 0)];

            // a level of groupings alone, followed by a level nesting sub-objects, groups the top
            // of the objects only: their sub-objects follow below them, not a second time in a group
            for (var index = 0; index < levels.Count; index++)
            {
                levels[index] = levels[index] with
                {
                    Nests = levels.Skip(index + 1).Any(x => x.Rules.Any(r => r.Rule.YieldsObjects && !r.Rule.FollowsLinks))
                };
            }

            return levels;
        }

        /// <summary>
        /// Builds the tree of one folder: expands its levels from the top, keeps the rows that
        /// hold a match and collects the objects it placed, those a level filter refused
        /// included.
        /// </summary>
        /// <param name="levels">The levels of the folder.</param>
        /// <param name="matched">The matches of the table.</param>
        /// <param name="placed">Collects the objects the tree places or refused on purpose.</param>
        /// <param name="context">The context of the build.</param>
        /// <returns>The root rows of the tree, unordered.</returns>
        private static List<HierarchyNode> Grow(List<Level> levels, HashSet<Guid> matched, HashSet<Guid> placed, HierarchyBuildContext context)
        {
            var roots = new List<HierarchyNode>();
            var refused = new HashSet<Guid>();
            IReadOnlyList<HierarchyNode> parents = [null];

            for (var index = 0; index < levels.Count; index++)
            {
                parents = Expand(levels[index], index, parents, roots, refused, context);
            }

            // a level of groupings alone yields the objects it groups
            var classesOnly = levels.All(x => x.Rules.Count > 0 && x.Rules.All(r => !r.Rule.YieldsObjects));

            foreach (var root in roots)
            {
                MarkRelevant(root, matched, levels[0]);
            }

            var kept = Keep(roots, matched, classesOnly, parentKept: true, attached: false);

            placed.UnionWith(refused);
            Collect(kept, placed);

            return kept;
        }

        /// <summary>
        /// Returns the id of a folder row: derived from its position and name, so the folder keeps
        /// its id - and its expanded state - from one answer to the next.
        /// </summary>
        /// <param name="index">The position of the folder in the path.</param>
        /// <param name="name">The name of the folder.</param>
        /// <returns>The id.</returns>
        private static Guid FolderId(int index, string name)
        {
            return new Guid(MD5.HashData(Encoding.UTF8.GetBytes($"folder|{index}|{name?.ToLowerInvariant()}")));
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

            // a level of groupings alone finds no new rows below an object: it arranges the objects
            // the level above placed, in groups where they stand, and hands them on
            if (level.Rules.Count == 0)
            {
                Regroup(level, index, [.. real.Where(x => x.IsObject)], roots, refused, context, produced);
                parents = [.. parents.Where(x => x is not { IsObject: true })];
            }

            foreach (var parent in parents)
            {
                var seen = new HashSet<(bool, Guid)>((parent?.Children ?? []).Select(x => x.Key));
                var rows = new List<HierarchyNode>();

                foreach (var (rule, settings) in level.Rules)
                {
                    if (parent is { IsObject: true } && !rule.AppliesBelowObjects)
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

                if (level.Rules.Count == 0)
                {
                    rows.AddRange(InReach(parent, seen, level.Nests, context));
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
                rows = Group(rows, level.Groups, 0, parent, index, context);

                (parent?.Children ?? roots).AddRange(rows);
                Walk(rows, x => !x.Refused && !x.IsGroup, produced);
            }

            return produced;
        }

        /// <summary>
        /// Returns the rows a level of groupings alone groups at the root or below a class: the
        /// table's objects, or those of the class. When a later level nests sub-objects, only the
        /// top of them - the objects whose parent is not shown in the same place - since the rest
        /// follow below their parent.
        /// </summary>
        /// <param name="parent">The class row of the level above, or null at the root.</param>
        /// <param name="seen">The rows already below the parent, which are not added again.</param>
        /// <param name="nests">Whether a later level nests sub-objects.</param>
        /// <param name="context">The context of the build.</param>
        /// <returns>The rows, admitted below the parent.</returns>
        private static List<HierarchyNode> InReach(HierarchyNode parent, HashSet<(bool, Guid)> seen, bool nests, HierarchyBuildContext context)
        {
            var result = new List<HierarchyNode>();

            if (parent is { IsObject: true })
            {
                return result;
            }

            IEnumerable<ObjectEntity> items;

            if (parent is null)
            {
                items = nests ? context.ObjectsBelow(null) : context.Population;
            }
            else
            {
                var classId = parent.Class.Id;

                // as the sub-objects rule takes the top of a class: no parent in the table, or one
                // of another class and therefore shown elsewhere
                items = nests
                    ? context.ObjectsOf(classId).Where(x => x.ParentId is not { } parentId ||
                        !context.InPopulation(parentId) ||
                        context.ResolveObjects([parentId]).GetValueOrDefault(parentId)?.ClassId != classId)
                    : context.ObjectsOf(classId);
            }

            foreach (var item in items)
            {
                var node = HierarchyNode.Of(item);

                if (seen.Add(node.Key) && context.Admit(parent, node))
                {
                    result.Add(node);
                }
            }

            return result;
        }

        /// <summary>
        /// Arranges the objects the level above placed into the groups of a level of groupings
        /// alone, where they stand: the rows the level above placed below the same row are grouped
        /// together, below that row, so a second level of groups subdivides the groups of the
        /// first. Rows nested within the level above stay below the row they hang from. The filter
        /// of the level leaves out the objects it refuses, unless rows hang below them.
        /// </summary>
        /// <param name="level">The level of groupings.</param>
        /// <param name="index">The index of the level.</param>
        /// <param name="objects">The object rows of the level above.</param>
        /// <param name="roots">The root rows.</param>
        /// <param name="refused">Collects the objects the filter refused.</param>
        /// <param name="context">The context of the build.</param>
        /// <param name="produced">Collects the rows the next level expands.</param>
        private static void Regroup
        (
            Level level,
            int index,
            List<HierarchyNode> objects,
            List<HierarchyNode> roots,
            HashSet<Guid> refused,
            HierarchyBuildContext context,
            List<HierarchyNode> produced
        )
        {
            var dropped = new HashSet<HierarchyNode>();

            // the heads of the level above: not nested below an object of that same level
            var heads = objects.Where(x => x.Parent is not { IsObject: true } || x.Parent.Level != x.Level);

            foreach (var bucket in heads.GroupBy(x => x.Parent).ToList())
            {
                var container = bucket.Key;
                var siblings = container?.Children ?? roots;
                var members = new List<HierarchyNode>();

                foreach (var row in bucket)
                {
                    if (!Accepts(level, row))
                    {
                        refused.Add(row.Id);

                        if (row.Children.Count == 0)
                        {
                            dropped.Add(row);

                            continue;
                        }

                        row.Refused = true;
                    }

                    members.Add(row);
                }

                siblings.RemoveAll(x => dropped.Contains(x) || members.Contains(x));
                siblings.AddRange(Group(members, level.Groups, 0, container, index, context));
            }

            produced.AddRange(objects.Where(x => !x.Refused && !dropped.Contains(x)));
        }

        /// <summary>
        /// Arranges the object rows a level placed below a row into a group row per value of the
        /// column of a grouping, the groups of the next grouping nested inside. Class rows stay
        /// where they are; a row that cannot be admitted any more leaves its objects ungrouped.
        /// </summary>
        /// <param name="rows">The rows the level placed below the parent.</param>
        /// <param name="groups">The groupings of the level.</param>
        /// <param name="position">The grouping to apply.</param>
        /// <param name="parent">The row the groups are placed below, or null at the root.</param>
        /// <param name="index">The index of the level.</param>
        /// <param name="context">The context of the build.</param>
        /// <returns>The rows, grouped.</returns>
        private static List<HierarchyNode> Group
        (
            List<HierarchyNode> rows,
            IReadOnlyList<HierarchyPathRule> groups,
            int position,
            HierarchyNode parent,
            int index,
            HierarchyBuildContext context
        )
        {
            if (position >= groups.Count || !rows.Any(x => x.IsObject))
            {
                return rows;
            }

            var field = groups[position].Field;
            var result = rows.Where(x => !x.IsObject).ToList();
            var buckets = new Dictionary<string, (string Value, string Label, List<HierarchyNode> Rows)>(StringComparer.CurrentCultureIgnoreCase);
            var order = new List<string>();

            foreach (var row in rows.Where(x => x.IsObject))
            {
                var (value, label) = context.GroupValue(field, row.Object);
                var key = value ?? string.Empty;

                if (!buckets.TryGetValue(key, out var bucket))
                {
                    bucket = (value, label, []);
                    buckets[key] = bucket;
                    order.Add(key);
                }

                bucket.Rows.Add(row);
            }

            foreach (var key in order)
            {
                var (value, label, members) = buckets[key];
                var node = HierarchyNode.Of(new HierarchyGroup(GroupId(parent, index, field, key), field, value, label));

                if (!context.Admit(parent, node))
                {
                    result.AddRange(members);

                    continue;
                }

                node.Level = index;

                foreach (var member in members)
                {
                    member.Replace(node);
                }

                node.Children.AddRange(Group(members, groups, position + 1, node, index, context));
                result.Add(node);
            }

            return result;
        }

        /// <summary>
        /// Returns the id of a group row: derived from the row above, the level, the column and
        /// the value, so the same group keeps its id from one answer to the next.
        /// </summary>
        /// <param name="parent">The row above, or null at the root.</param>
        /// <param name="index">The index of the level.</param>
        /// <param name="field">The column.</param>
        /// <param name="value">The value, blank for none.</param>
        /// <returns>The id.</returns>
        private static Guid GroupId(HierarchyNode parent, int index, string field, string value)
        {
            var text = $"{parent?.Id}|{index}|{field}|{value?.ToLowerInvariant()}";

            return new Guid(MD5.HashData(Encoding.UTF8.GetBytes(text)));
        }

        /// <summary>
        /// Applies the filter of the folder to the rows a level produced, keeping a refused row only as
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

                if (row.Refused && row.IsObject)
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
        /// Returns whether the filter of the folder accepts a row of a level. A filter that does not apply to
        /// the kind of row - one naming object attributes, asked of a class - accepts it.
        /// </summary>
        /// <param name="level">The level.</param>
        /// <param name="row">The row.</param>
        /// <param name="includeLinked">Whether linked rows are accepted regardless of their field values.</param>
        /// <returns>True when the row is accepted.</returns>
        private static bool Accepts(Level level, HierarchyNode row, bool includeLinked = true)
        {
            // a linked record is attached to the row that links to it, shown whatever the
            // filters say, as the table's own filters treat it
            if (includeLinked && row.IsLink)
            {
                return true;
            }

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
        /// <param name="folder">The first level, which carries the filter shared by the folder.</param>
        /// <returns>Whether the row holds a match.</returns>
        private static bool MarkRelevant(HierarchyNode node, HashSet<Guid> matched, Level folder)
        {
            var below = false;

            foreach (var child in node.Children)
            {
                below |= MarkRelevant(child, matched, folder);
            }

            node.Relevant = below || (node.IsObject && !node.Refused && matched.Contains(node.Id)
                && (!node.IsLink || Accepts(folder, node, includeLinked: false)));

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
                // a group holding linked records hangs below a kept row the way they would
                var keep = attached
                    || node.Relevant
                    || (node.IsLink && parentKept)
                    || (node.IsGroup && parentKept && node.Children.Any(x => x.IsLink))
                    || (classesOnly && node.IsClass);

                if (!keep)
                {
                    continue;
                }

                var below = attached || (node.IsLink && parentKept);
                var children = Keep(node.Children, matched, classesOnly, parentKept: true, attached: below);

                node.Children.Clear();
                node.Children.AddRange(children);
                node.IsContext = node.Refused || (node.IsObject && !below && !matched.Contains(node.Id));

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
                if (node.IsObject)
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
            Walk(nodes, x => x.IsObject, all);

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
        /// Orders every level: folders in the order of the path, classes by name, then groups by
        /// their label - the one of the objects without a value last - then objects by their rank.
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
                .OrderBy(x => x.node.IsFolder ? -1 : x.node.IsClass ? 0 : x.node.IsGroup ? 1 : 2)
                .ThenBy(x => x.node.IsFolder ? x.node.Folder.Index : 0)
                .ThenBy(x => x.node.IsGroup && x.node.Group.IsEmpty ? 1 : 0)
                .ThenBy(x => x.node.IsClass ? x.node.Class.Name ?? string.Empty : x.node.IsGroup ? x.node.Group.Label ?? string.Empty : string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(x => x.node.IsObject ? rank.GetValueOrDefault(x.node.Id, int.MaxValue) : 0)
                .ThenBy(x => x.position)
                .Select(x => x.node)];
        }

        /// <summary>
        /// A level with its rules resolved and its filter compiled.
        /// </summary>
        /// <param name="Rules">The rules and their settings.</param>
        /// <param name="Groups">The groupings, in their order.</param>
        /// <param name="ObjectFilter">The filter for object rows, or null.</param>
        /// <param name="ClassFilter">The filter for class rows, or null.</param>
        private sealed record Level
        (
            List<(IHierarchyRule Rule, HierarchyPathRule Settings)> Rules,
            List<HierarchyPathRule> Groups,
            Func<ObjectEntity, bool> ObjectFilter,
            Func<Class, bool> ClassFilter
        )
        {
            /// <summary>
            /// Returns whether a later level of the folder nests sub-objects.
            /// </summary>
            public bool Nests { get; init; }
        }
    }

    /// <summary>
    /// The tree a hierarchy path built.
    /// </summary>
    /// <param name="Roots">The root rows, ordered.</param>
    /// <param name="Truncated">Whether the tree was cut at its size limit.</param>
    public sealed record HierarchyBuildResult(IReadOnlyList<HierarchyNode> Roots, bool Truncated);
}
