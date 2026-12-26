using KleeneStar.Core.WebControl;
using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRelation;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebCore.WebMessage;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Draws the objects of one kind of a workspace as a graph. An edge is a value of a
    /// reference field, a relation between two objects or the step from an object to its
    /// parent.
    /// </summary>
    /// <remarks>
    /// The graph starts from the objects the view's search and filters select and shows each
    /// of them with everything one step away, in either direction. An object at the other end
    /// may belong to another kind or workspace; it is read like any other object, so what the
    /// reader may not see is neither a node nor the end of an edge.
    /// </remarks>
    public static class ObjectGraphProjection
    {
        /// <summary>
        /// The most nodes a graph holds. Beyond it the picture says nothing and the layout
        /// simulation of the client no longer keeps up.
        /// </summary>
        public const int MaxNodes = 400;

        /// <summary>
        /// Builds the graph of the workspace the route names.
        /// </summary>
        /// <param name="request">The incoming request.</param>
        /// <param name="kind">The object kind of the view.</param>
        /// <param name="narrow">The search and filters of the view.</param>
        /// <returns>The graph, empty when the route names no workspace.</returns>
        public static RestApiGraphResult Build(IRequest request, string kind, Func<IEnumerable<ObjectEntity>, IEnumerable<ObjectEntity>> narrow)
        {
            var workspaceKey = request?.GetParameter<WorkspaceKeyParameter>()?.Value;
            var workspace = CoreHub.WorkspaceManager.GetWorkspaceByKey(workspaceKey);

            if (workspace is null)
            {
                return new RestApiGraphResult() { Nodes = [], Edges = [] };
            }

            var candidates = CoreHub.ObjectManager
                .GetObjects(new Query<ObjectEntity>()
                    .WhereEquals(x => x.WorkspaceId, workspace.Id)
                    .WhereEquals(x => x.Kind, kind))
                .Where(x => x.State == WorkspaceState.Active)
                .ToList();

            var seeds = narrow(candidates)
                .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .Take(MaxNodes)
                .ToDictionary(x => x.Id);

            var links = CollectLinks(candidates, seeds.Keys.ToHashSet(), request);
            var nodes = new Dictionary<Guid, ObjectEntity>(seeds);
            var known = candidates.ToDictionary(x => x.Id);

            // the other ends, the ones outside the view read one by one through the object
            // manager, which answers only what the reader may see
            foreach (var id in links.SelectMany(x => new[] { x.From, x.To }).Distinct())
            {
                if (nodes.Count >= MaxNodes || nodes.ContainsKey(id))
                {
                    continue;
                }

                var @object = known.TryGetValue(id, out var candidate) ? candidate : CoreHub.ObjectManager.GetObject(id);

                if (@object is not null)
                {
                    nodes[id] = @object;
                }
            }

            return new RestApiGraphResult()
            {
                Nodes = [.. nodes.Values.Select(ToNode)],
                Edges = [.. links
                    .Where(x => nodes.ContainsKey(x.From) && nodes.ContainsKey(x.To))
                    .Distinct()
                    .Select((x, index) => new RestApiGraphEdge()
                    {
                        Id = "e" + index.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        From = x.From.ToString(),
                        To = x.To.ToString(),
                        Label = x.Label
                    })]
            };
        }

        /// <summary>
        /// Collects the connections that touch one of the seeds.
        /// </summary>
        /// <param name="candidates">The active objects of the kind in the workspace.</param>
        /// <param name="seeds">The ids of the objects the view selects.</param>
        /// <param name="request">The request, for the culture of the labels.</param>
        /// <returns>The connections.</returns>
        private static List<(Guid From, Guid To, string Label)> CollectLinks(IReadOnlyList<ObjectEntity> candidates, HashSet<Guid> seeds, IRequest request)
        {
            var links = new List<(Guid From, Guid To, string Label)>();

            void Add(Guid from, Guid to, string label)
            {
                if (from != to && (seeds.Contains(from) || seeds.Contains(to)))
                {
                    links.Add((from, to, label));
                }
            }

            // reference fields: every object of the view is read, so that a selected object
            // also shows who points at it
            foreach (var group in candidates.GroupBy(x => x.ClassId))
            {
                var fields = ClassFields.All(group.Key)
                    .Where(x => !x.Deprecated && x.State == FieldState.Active
                        && x.FieldType is FieldType.Reference or FieldType.CascadingReference)
                    .ToDictionary(x => x.Id);

                if (fields.Count == 0)
                {
                    continue;
                }

                foreach (var (at, data) in CoreHub.ValueManager.GetData(group.Select(x => x.Id), fields.Keys))
                {
                    var field = fields[at.FieldId];
                    var targets = CascadingReference.ReadPath(data) ?? [];

                    // the steps of a cascade lead to the choice; only the choice is the link
                    foreach (var target in field.FieldType == FieldType.CascadingReference ? targets.TakeLast(1) : targets)
                    {
                        Add(at.ObjectId, target, field.DisplayName ?? field.Name);
                    }
                }
            }

            foreach (var @object in candidates.Where(x => x.ParentId.HasValue))
            {
                Add(@object.Id, @object.ParentId.Value, I18N.Translate(request, "kleenestar.core:object.view.graph.parent"));
            }

            var ids = seeds.ToArray();
            var types = CoreHub.ObjectRelationTypeManager.GetRelationTypes()
                .ToDictionary(x => x.Key, x => x.Label, StringComparer.OrdinalIgnoreCase);
            var relations = CoreHub.ObjectRelationManager.GetRelationsFrom(ids)
                .Concat(CoreHub.ObjectRelationManager.GetRelationsTo(ids))
                .Where(x => x.Status != RelationStatus.Obsolete && x.TargetObjectId.HasValue)
                .DistinctBy(x => x.Id);

            foreach (var relation in relations)
            {
                var label = types.TryGetValue(relation.TypeKey ?? string.Empty, out var key) ? I18N.Translate(request, key) : relation.TypeKey;

                Add(relation.SourceObjectId, relation.TargetObjectId.Value, label);
            }

            return links;
        }

        /// <summary>
        /// Projects an object into a node.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <returns>The node.</returns>
        private static RestApiGraphNode ToNode(ObjectEntity @object)
        {
            return new RestApiGraphNode()
            {
                Id = @object.Id.ToString(),
                Label = @object.Key,
                Description = @object.Summary,
                Image = ObjectIcon.Uri(@object),
                Uri = CoreHub.ObjectKindManager.ResolveDetailUri(@object)?.ToString(),
                Shape = "rect"
            };
        }
    }
}
