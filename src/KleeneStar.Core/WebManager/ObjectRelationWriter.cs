using KleeneStar.Core.WebRestApi;
using System;
using System.Linq;
using WebExpress.WebApp.WebRelation;
using ObjectEntity = KleeneStar.Model.Entities.Object;
using ObjectRelation = KleeneStar.Model.Entities.ObjectRelation;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// Relates two objects for a caller that has no form, under the rules of the relation
    /// endpoint: the type exists and is active, takes the target's class and its cardinality is
    /// kept.
    /// </summary>
    public static class ObjectRelationWriter
    {
        /// <summary>
        /// Relates two objects. The caller's permission is the endpoint's question.
        /// </summary>
        /// <param name="source">The source end (it blocks, it contains).</param>
        /// <param name="target">The target end.</param>
        /// <param name="typeKey">The key of the relation type.</param>
        /// <param name="comment">A remark, or <see langword="null"/>.</param>
        /// <param name="identityId">The acting identity.</param>
        /// <returns>The stored relation.</returns>
        /// <exception cref="ObjectWriteException">The relation is refused.</exception>
        public static ObjectRelation Add(ObjectEntity source, ObjectEntity target, string typeKey, string comment, Guid identityId)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentNullException.ThrowIfNull(target);

            var type = CoreHub.ObjectRelationTypeManager.GetRelationType(typeKey?.Trim());

            if (type is not { Active: true })
            {
                throw new ObjectWriteException($"There is no active relation type '{typeKey}'.");
            }

            var relation = new Relation
            {
                System = type.System,
                Type = type.Key,
                Direction = RelationDirection.Bidirectional,
                Status = RelationStatus.Active,
                Source = ObjectRelationProjection.ToReference(source),
                Target = ObjectRelationProjection.ToReference(target),
                Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim()
            };
            var neighbours = new[] { source.Id, target.Id }
                .Distinct()
                .SelectMany(CoreHub.ObjectRelationManager.GetRelations)
                .DistinctBy(x => x.Id)
                .Select(ObjectRelationProjection.ToRelation)
                .Where(x => x is not null)
                .ToList();
            var validation = RelationRegistry.Validate(relation, _ => true, neighbours);

            if (!validation.IsValid)
            {
                throw new ObjectWriteException($"The relation '{type.Key}' from {source.Key} to {target.Key} is not allowed: it exists already, exceeds the cardinality of its type or does not take the class of the target.");
            }

            var entity = ObjectRelationProjection.ToEntity(relation, identityId)
                ?? throw new ObjectWriteException("The relation could not be stored.");

            CoreHub.ObjectRelationManager.Add(entity);

            return entity;
        }
    }
}
