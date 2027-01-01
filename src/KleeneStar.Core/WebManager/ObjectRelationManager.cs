using KleeneStar.Model;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebApp.WebRelation;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Manages the semantic relations an object holds - to other objects of the installation
    /// and to addresses outside it.
    /// </summary>
    public sealed class ObjectRelationManager : IObjectRelationManager
    {
        private readonly IComponentHub _componentHub;
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>
        /// Raised when a new relation has been established.
        /// </summary>
        public event EventHandler<ObjectRelation> RelationAdded;

        /// <summary>
        /// Raised when an existing relation has been changed.
        /// </summary>
        public event EventHandler<ObjectRelation> RelationUpdated;

        /// <summary>
        /// Raised when an existing relation has been removed.
        /// </summary>
        public event EventHandler<ObjectRelation> RelationRemoved;

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub.</param>
        /// <param name="httpServerContext">The HTTP server context.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private ObjectRelationManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _componentHub = componentHub;
            _httpServerContext = httpServerContext;
        }

        /// <summary>
        /// Returns every relation the supplied object takes part in, from either end.
        /// </summary>
        /// <param name="objectId">The id of the object.</param>
        /// <returns>The relations of the object.</returns>
        public IEnumerable<ObjectRelation> GetRelations(Guid objectId)
        {
            var query = new Query<ObjectRelation>()
                .Where(x => x.SourceObjectId == objectId || x.TargetObjectId == objectId);

            return ModelHub.GetObjectRelations(query);
        }

        /// <summary>
        /// Returns every relation running between two of the supplied objects, in one read.
        /// </summary>
        /// <param name="objectIds">The ids of the objects.</param>
        /// <returns>The relations whose source and target are both among the objects.</returns>
        public IEnumerable<ObjectRelation> GetRelationsAmong(IEnumerable<Guid> objectIds)
        {
            var ids = (objectIds ?? []).Distinct().ToList();

            if (ids.Count == 0)
            {
                return [];
            }

            var query = new Query<ObjectRelation>()
                .Where(x => ids.Contains(x.SourceObjectId) && x.TargetObjectId != null && ids.Contains(x.TargetObjectId.Value));

            return ModelHub.GetObjectRelations(query);
        }

        /// <summary>
        /// Returns every relation one of the supplied objects is the source of.
        /// </summary>
        /// <param name="sourceIds">The ids of the source objects.</param>
        /// <returns>The relations whose source is among the objects.</returns>
        public IEnumerable<ObjectRelation> GetRelationsFrom(IEnumerable<Guid> sourceIds)
        {
            var result = new List<ObjectRelation>();

            // a parameterized list may be sent as one parameter per element, and SQL Server
            // accepts at most 2100 of them in a statement
            foreach (var chunk in (sourceIds ?? []).Distinct().Chunk(500))
            {
                var query = new Query<ObjectRelation>()
                    .Where(x => chunk.Contains(x.SourceObjectId));

                result.AddRange(ModelHub.GetObjectRelations(query));
            }

            return result;
        }

        /// <summary>
        /// Returns every relation one of the supplied objects is the target of, in as few reads
        /// as the number of ids allows - the counterpart of <see cref="GetRelationsFrom"/> for a
        /// walk that follows links backwards, from what is blocked to what blocks it.
        /// </summary>
        /// <param name="targetIds">The ids of the target objects.</param>
        /// <returns>The relations whose target is among the objects.</returns>
        public IEnumerable<ObjectRelation> GetRelationsTo(IEnumerable<Guid> targetIds)
        {
            var result = new List<ObjectRelation>();

            // chunked for the same parameter limit as the reads by source
            foreach (var chunk in (targetIds ?? []).Distinct().Chunk(500))
            {
                var query = new Query<ObjectRelation>()
                    .Where(x => x.TargetObjectId.HasValue && chunk.Contains(x.TargetObjectId.Value));

                result.AddRange(ModelHub.GetObjectRelations(query));
            }

            return result;
        }

        /// <summary>
        /// Returns the ends of the relations between objects, without reading the objects.
        /// Obsolete relations, relations to an address and one of an object to itself are left
        /// out. The ends are not narrowed to what the caller may read.
        /// </summary>
        /// <param name="typeKey">The key of the relation type, or <see langword="null"/> for every type.</param>
        /// <param name="objectIds">The ids one end has to be among, or <see langword="null"/> for every relation.</param>
        /// <returns>The ends, each pair once per type.</returns>
        public IReadOnlyCollection<ObjectLink> GetLinks(string typeKey = null, IReadOnlyCollection<Guid> objectIds = null)
        {
            if (objectIds is null)
            {
                return [.. ModelHub.GetObjectRelationEnds(typeKey, null).Select(x => new ObjectLink(x.SourceId, x.TargetId, x.TypeKey)).Distinct()];
            }

            var result = new HashSet<ObjectLink>();

            // chunked for the same parameter limit as the reads by source
            foreach (var chunk in objectIds.Distinct().Chunk(500))
            {
                result.UnionWith(ModelHub.GetObjectRelationEnds(typeKey, chunk).Select(x => new ObjectLink(x.SourceId, x.TargetId, x.TypeKey)));
            }

            return result;
        }

        /// <summary>
        /// Returns a single relation by its unique identifier.
        /// </summary>
        /// <param name="id">The id of the relation.</param>
        /// <returns>The relation, or <see langword="null"/> when it is unknown.</returns>
        public ObjectRelation GetRelation(Guid id)
        {
            return ModelHub.GetObjectRelation(id);
        }

        /// <summary>
        /// Returns how many stored relations carry the supplied type.
        /// </summary>
        /// <param name="typeKey">The key of the relation type.</param>
        /// <returns>The number of relations.</returns>
        public int GetUsage(string typeKey)
        {
            return ModelHub.CountObjectRelations(typeKey);
        }

        /// <summary>
        /// Establishes the supplied relation.
        /// </summary>
        public IObjectRelationManager Add(ObjectRelation relation)
        {
            ArgumentNullException.ThrowIfNull(relation);

            Normalize(relation);
            ModelHub.Add(relation);

            RelationAdded?.Invoke(this, relation);

            return this;
        }

        /// <summary>
        /// Applies the changeable fields of the supplied relation.
        /// </summary>
        public IObjectRelationManager Update(ObjectRelation relation)
        {
            ArgumentNullException.ThrowIfNull(relation);

            Normalize(relation);
            ModelHub.Update(relation);

            RelationUpdated?.Invoke(this, relation);

            return this;
        }

        /// <summary>
        /// Removes the supplied relation.
        /// </summary>
        public IObjectRelationManager Remove(ObjectRelation relation)
        {
            ArgumentNullException.ThrowIfNull(relation);

            ModelHub.Remove(relation);

            RelationRemoved?.Invoke(this, relation);

            return this;
        }

        /// <summary>
        /// Removes a relation, provided nobody changed it since it was read.
        /// </summary>
        /// <param name="relation">The relation to remove. Cannot be null.</param>
        /// <param name="expected">The <see cref="ObjectRelation.Updated"/> the caller read.</param>
        /// <exception cref="InvalidOperationException">The relation was changed meanwhile.</exception>
        public IObjectRelationManager Remove(ObjectRelation relation, DateTime expected)
        {
            ArgumentNullException.ThrowIfNull(relation);

            if (!ModelHub.TryRemoveObjectRelation(relation.Id, expected))
            {
                throw new InvalidOperationException("The relation was changed meanwhile.");
            }

            RelationRemoved?.Invoke(this, relation);

            return this;
        }

        /// <summary>
        /// Spells the type and the system of a relation as they are registered. Both are known
        /// ignoring case, so a request may spell them otherwise, while the store compares them.
        /// </summary>
        /// <param name="relation">The relation about to be stored.</param>
        private static void Normalize(ObjectRelation relation)
        {
            var types = ModelHub.GetObjectRelationTypes().ToList();

            // an unknown type stays as it is; whether it is accepted is decided elsewhere
            if (!types.Any(x => x.Key == relation.TypeKey))
            {
                relation.TypeKey = types
                    .FirstOrDefault(x => string.Equals(x.Key, relation.TypeKey, StringComparison.OrdinalIgnoreCase))
                    ?.Key ?? relation.TypeKey;
            }

            if (string.Equals(relation.System, RelationSystem.Object, StringComparison.OrdinalIgnoreCase))
            {
                relation.System = RelationSystem.Object;
            }
        }

        /// <summary>
        /// Releases unmanaged resources reserved during use.
        /// </summary>
        public void Dispose()
        {
            GC.SuppressFinalize(this);
        }
    }
}
