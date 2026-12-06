using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRelation;
using WebExpress.WebIndex.Queries;

using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// What the rules of a hierarchy path read while a tree is built: the classes and objects of
    /// the table, the links between objects and the objects those links reach, plus the bounds
    /// that keep a tree finite.
    /// </summary>
    /// <remarks>
    /// Links and linked objects are read in bulk and cached for the build, so a level costs one
    /// read however many rows it has. Linked objects are read through the object manager, so the
    /// security levels and the read grants of the caller apply to them as to every other read.
    /// </remarks>
    public sealed class HierarchyBuildContext
    {
        /// <summary>
        /// The depth past which a branch is cut. A chain of links expanded into a tree grows
        /// quickly, and no reader follows it that deep.
        /// </summary>
        public const int MaxDepth = 64;

        /// <summary>
        /// The number of rows past which a tree is cut, so one path over a dense link graph
        /// cannot build an answer no client can draw.
        /// </summary>
        public const int DefaultBudget = 5000;

        private readonly Func<IEnumerable<Guid>, IEnumerable<ObjectRelation>> _relationsFrom;
        private readonly Func<IEnumerable<Guid>, IEnumerable<ObjectRelation>> _relationsTo;
        private readonly Func<IEnumerable<Guid>, IEnumerable<ObjectEntity>> _resolve;
        private readonly Func<string, ObjectEntity, (string Value, string Label)> _groupValue;
        private readonly Dictionary<Guid, List<ObjectRelation>> _outgoing = [];
        private readonly Dictionary<Guid, List<ObjectRelation>> _incoming = [];
        private readonly Dictionary<Guid, ObjectEntity> _objects = [];
        private readonly HashSet<Guid> _unreadable = [];
        private readonly HashSet<Guid> _population;
        private readonly ILookup<Guid?, Class> _classesByParent;
        private readonly ILookup<Guid?, Class> _classesByBase;
        private readonly ILookup<Guid, ObjectEntity> _objectsByClass;
        private readonly ILookup<Guid?, ObjectEntity> _objectsByParent;
        private int _used;

        /// <summary>
        /// Returns the classes the table offers, the rows of the class rules.
        /// </summary>
        public IReadOnlyList<Class> Classes { get; }

        /// <summary>
        /// Returns the objects of the table in its current lifecycle scope, before its search and
        /// quickfilters; the rows of the object rules are drawn from here.
        /// </summary>
        public IReadOnlyList<ObjectEntity> Population { get; }

        /// <summary>
        /// Returns how many rows a tree may hold.
        /// </summary>
        public int Budget { get; }

        /// <summary>
        /// Returns whether the tree was cut because it reached <see cref="Budget"/>.
        /// </summary>
        public bool Truncated { get; private set; }

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="classes">The classes the table offers.</param>
        /// <param name="population">The objects of the table.</param>
        /// <param name="relationsFrom">Reads the relations the objects are the source of.</param>
        /// <param name="relationsTo">Reads the relations the objects are the target of.</param>
        /// <param name="resolve">Reads objects by id, narrowed to what the caller may read.</param>
        /// <param name="budget">The number of rows a tree may hold.</param>
        /// <param name="groupValue">
        /// Reads the value of an object in a column of the table, which a grouping groups by, and
        /// the label the table shows for it; null groups every object as having no value.
        /// </param>
        public HierarchyBuildContext
        (
            IEnumerable<Class> classes,
            IEnumerable<ObjectEntity> population,
            Func<IEnumerable<Guid>, IEnumerable<ObjectRelation>> relationsFrom,
            Func<IEnumerable<Guid>, IEnumerable<ObjectRelation>> relationsTo,
            Func<IEnumerable<Guid>, IEnumerable<ObjectEntity>> resolve,
            int budget = DefaultBudget,
            Func<string, ObjectEntity, (string Value, string Label)> groupValue = null
        )
        {
            Classes = [.. (classes ?? []).Where(x => x is not null).DistinctBy(x => x.Id)];
            Population = [.. (population ?? []).Where(x => x is not null).DistinctBy(x => x.Id)];
            Budget = budget;

            _relationsFrom = relationsFrom ?? (_ => []);
            _relationsTo = relationsTo ?? (_ => []);
            _resolve = resolve ?? (_ => []);
            _groupValue = groupValue ?? ((_, _) => (null, null));

            var classIds = Classes.Select(x => x.Id).ToHashSet();

            // a class whose parent or base lies outside the table starts a tree of its own
            _classesByParent = Classes.ToLookup(x => x.ParentId is { } id && classIds.Contains(id) ? x.ParentId : null);
            _classesByBase = Classes.ToLookup(x => x.InheritedId is { } id && classIds.Contains(id) ? x.InheritedId : null);

            _population = Population.Select(x => x.Id).ToHashSet();
            _objectsByClass = Population.ToLookup(x => x.ClassId);
            _objectsByParent = Population.ToLookup(x => x.ParentId is { } id && _population.Contains(id) ? x.ParentId : null);

            foreach (var item in Population)
            {
                _objects[item.Id] = item;
            }
        }

        /// <summary>
        /// Creates the context of a table, reading links and linked objects through the managers.
        /// </summary>
        /// <param name="classes">The classes the table offers.</param>
        /// <param name="population">The objects of the table.</param>
        /// <param name="groupValue">Reads the value of an object in a column of the table, or null.</param>
        /// <returns>The context.</returns>
        public static HierarchyBuildContext Create
        (
            IEnumerable<Class> classes,
            IEnumerable<ObjectEntity> population,
            Func<string, ObjectEntity, (string Value, string Label)> groupValue = null
        )
        {
            return new HierarchyBuildContext
            (
                classes,
                population,
                ids => CoreHub.ObjectRelationManager.GetRelationsFrom(ids),
                ids => CoreHub.ObjectRelationManager.GetRelationsTo(ids),
                ReadObjects,
                groupValue: groupValue
            );
        }

        /// <summary>
        /// Returns the value of an object in a column of the table, which a grouping groups by,
        /// and the label the table shows for it.
        /// </summary>
        /// <param name="field">The id of the column.</param>
        /// <param name="item">The object.</param>
        /// <returns>The value, blank for none, and its label.</returns>
        public (string Value, string Label) GroupValue(string field, ObjectEntity item)
        {
            var (value, label) = _groupValue(field, item);

            value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

            return (value, string.IsNullOrWhiteSpace(label) ? value : label);
        }

        /// <summary>
        /// Reads objects by id through the object manager, which narrows them to what the caller
        /// may read.
        /// </summary>
        /// <param name="ids">The ids.</param>
        /// <returns>The readable objects.</returns>
        private static IEnumerable<ObjectEntity> ReadObjects(IEnumerable<Guid> ids)
        {
            var result = new List<ObjectEntity>();

            // chunked for the parameter limit of SQL Server
            foreach (var chunk in ids.Distinct().Chunk(500))
            {
                result.AddRange(CoreHub.ObjectManager.GetObjects(new Query<ObjectEntity>().Where(x => chunk.Contains(x.Id))));
            }

            return result;
        }

        /// <summary>
        /// Returns whether an object belongs to the table.
        /// </summary>
        /// <param name="id">The id of the object.</param>
        /// <returns>True when the object is part of the population.</returns>
        public bool InPopulation(Guid id)
        {
            return _population.Contains(id);
        }

        /// <summary>
        /// Returns the classes filed below a class, or the classes at the top of the structure.
        /// </summary>
        /// <param name="parentId">The parent class, or null for the top.</param>
        /// <returns>The classes.</returns>
        public IEnumerable<Class> ClassesBelow(Guid? parentId)
        {
            return _classesByParent[parentId];
        }

        /// <summary>
        /// Returns the classes derived from a class, or the classes that derive from none.
        /// </summary>
        /// <param name="baseId">The base class, or null for the roots of the inheritance.</param>
        /// <returns>The classes.</returns>
        public IEnumerable<Class> ClassesDerivedFrom(Guid? baseId)
        {
            return _classesByBase[baseId];
        }

        /// <summary>
        /// Returns the objects of the table that belong to a class.
        /// </summary>
        /// <param name="classId">The class.</param>
        /// <returns>The objects.</returns>
        public IEnumerable<ObjectEntity> ObjectsOf(Guid classId)
        {
            return _objectsByClass[classId];
        }

        /// <summary>
        /// Returns the sub-objects of an object, or the objects of the table whose parent is not
        /// part of it.
        /// </summary>
        /// <param name="parentId">The parent object, or null for the roots.</param>
        /// <returns>The objects.</returns>
        public IEnumerable<ObjectEntity> ObjectsBelow(Guid? parentId)
        {
            return _objectsByParent[parentId];
        }

        /// <summary>
        /// Reads the links of objects in one go, so the rules can ask for them one by one.
        /// </summary>
        /// <param name="ids">The objects.</param>
        /// <param name="incoming">True for the links pointing at them, false for those leaving them.</param>
        public void PrefetchLinks(IEnumerable<Guid> ids, bool incoming)
        {
            var cache = incoming ? _incoming : _outgoing;
            var missing = (ids ?? []).Where(x => !cache.ContainsKey(x)).Distinct().ToList();

            if (missing.Count == 0)
            {
                return;
            }

            foreach (var id in missing)
            {
                cache[id] = [];
            }

            foreach (var relation in (incoming ? _relationsTo(missing) : _relationsFrom(missing)) ?? [])
            {
                // a relation to an address outside the installation reaches no row, and one that
                // stopped holding is history rather than structure
                if (relation?.TargetObjectId is not { } targetId ||
                    relation.Status == RelationStatus.Obsolete ||
                    !string.Equals(relation.System ?? RelationSystem.Object, RelationSystem.Object, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var key = incoming ? targetId : relation.SourceObjectId;

                if (cache.TryGetValue(key, out var list))
                {
                    list.Add(relation);
                }
            }
        }

        /// <summary>
        /// Returns the ids of the objects an object is linked with by the given relation types.
        /// </summary>
        /// <param name="id">The object.</param>
        /// <param name="types">The relation types; null or empty for every type.</param>
        /// <param name="incoming">True to follow links backwards, from target to source.</param>
        /// <returns>The ids of the linked objects, in the order the links were made.</returns>
        public IEnumerable<Guid> LinkedIds(Guid id, IReadOnlyCollection<string> types, bool incoming)
        {
            PrefetchLinks([id], incoming);

            var cache = incoming ? _incoming : _outgoing;

            return cache[id]
                .Where(x => types is null || types.Count == 0 || types.Contains(x.TypeKey, StringComparer.OrdinalIgnoreCase))
                .OrderBy(x => x.Created)
                .Select(x => incoming ? x.SourceObjectId : x.TargetObjectId.Value)
                .Where(x => x != id)
                .Distinct();
        }

        /// <summary>
        /// Returns objects by id: those of the table at once, the others read in one go and kept
        /// for the build. An object the caller may not read is left out.
        /// </summary>
        /// <param name="ids">The ids.</param>
        /// <returns>The readable objects by id.</returns>
        public IReadOnlyDictionary<Guid, ObjectEntity> ResolveObjects(IEnumerable<Guid> ids)
        {
            var wanted = (ids ?? []).Distinct().ToList();
            var missing = wanted.Where(x => !_objects.ContainsKey(x) && !_unreadable.Contains(x)).ToList();

            if (missing.Count > 0)
            {
                foreach (var item in _resolve(missing) ?? [])
                {
                    if (item is not null)
                    {
                        _objects[item.Id] = item;
                    }
                }

                // what did not come back is either gone or not the caller's to read; it is not
                // asked for again within the build
                _unreadable.UnionWith(missing.Where(x => !_objects.ContainsKey(x)));
            }

            return wanted
                .Where(_objects.ContainsKey)
                .ToDictionary(x => x, x => _objects[x]);
        }

        /// <summary>
        /// Admits a row below a parent: refused when it would close a cycle, reach past
        /// <see cref="MaxDepth"/> or exceed the <see cref="Budget"/>. Every rule places its rows
        /// through here.
        /// </summary>
        /// <param name="parent">The parent, or null at the root.</param>
        /// <param name="node">The row.</param>
        /// <returns>True when the row may be placed.</returns>
        public bool Admit(HierarchyNode parent, HierarchyNode node)
        {
            ArgumentNullException.ThrowIfNull(node);

            if (parent is not null && (parent.OnPath(node.Id) || parent.Depth + 1 >= MaxDepth))
            {
                return false;
            }

            if (_used >= Budget)
            {
                Truncated = true;

                return false;
            }

            _used++;
            node.Place(parent);

            return true;
        }
    }
}
