using KleeneStar.Core.WebParameter;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;
using WebExpress.WebUI.WebControl;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The state of one service level target on one object.
    /// </summary>
    /// <param name="Policy">The agreement.</param>
    /// <param name="Target">The target.</param>
    /// <param name="Evaluation">How the target stands.</param>
    public sealed record SlaTargetEvaluation(SlaPolicy Policy, SlaTarget Target, SlaEvaluation Evaluation)
    {
        /// <summary>
        /// Determines whether the target meets a condition of a search.
        /// </summary>
        /// <param name="condition">The condition.</param>
        /// <returns><see langword="true"/> when it does.</returns>
        public bool Meets(SlaCondition condition)
        {
            return condition switch
            {
                SlaCondition.Breached => Evaluation.Status == TypeStatusSla.Violated,
                SlaCondition.AtRisk => Evaluation.Status == TypeStatusSla.AtRisk,
                SlaCondition.Paused => Evaluation.Status == TypeStatusSla.Paused,
                SlaCondition.Met => Evaluation.IsSettled,
                _ => true
            };
        }
    }

    /// <summary>
    /// Evaluates every active service level target that applies to an object - the one answer
    /// the escalation rules, the compliance report and the WQL predicates read.
    /// </summary>
    public static class SlaEvaluations
    {
        /// <summary>
        /// The number of objects whose tags are read in one statement.
        /// </summary>
        private const int TagChunkSize = 500;

        /// <summary>
        /// Evaluates the targets of an object.
        /// </summary>
        /// <param name="object">The object.</param>
        /// <param name="now">The moment, in UTC.</param>
        /// <returns>One evaluation per applying target.</returns>
        public static IReadOnlyList<SlaTargetEvaluation> For(ObjectEntity @object, DateTime now)
        {
            if (@object is null)
            {
                return [];
            }

            var policies = CoreHub.SlaManager
                .GetSlas(@object.ClassId)
                .Where(x => x.State == SlaPolicyState.Active)
                .ToLookup(x => x.ClassId);

            return [.. For([@object], policies, now).Select(x => x.Evaluation)];
        }

        /// <summary>
        /// Evaluates the targets of many objects. What the policies ask of the objects is read
        /// once per class, not once per object.
        /// </summary>
        /// <param name="objects">The objects; their id, class and stamps are read.</param>
        /// <param name="policies">The active policies by the class they belong to.</param>
        /// <param name="now">The moment, in UTC like the stamps of the objects.</param>
        /// <returns>One evaluation per object and applying target.</returns>
        public static IEnumerable<(ObjectEntity Object, SlaTargetEvaluation Evaluation)> For(IEnumerable<ObjectEntity> objects, ILookup<Guid, SlaPolicy> policies, DateTime now)
        {
            foreach (var group in objects.Where(x => policies.Contains(x.ClassId)).GroupBy(x => x.ClassId))
            {
                var agreements = policies[group.Key].ToList();
                var ids = group.Select(x => x.Id).ToList();
                var workflows = SlaClock.GetWorkflows(group.Key, CoreHub.FieldManager, CoreHub.WorkflowManager).ToList();

                // an object is asked for its priority and its tags only when a policy names some
                var rules = agreements.SelectMany(x => x.Scope ?? []).Select(x => x.RuleType).ToHashSet();
                var priorities = rules.Contains(SlaScopeRuleType.Priority)
                    ? CoreHub.PriorityManager.GetPriorities(new ClassIdParameter(group.Key)).ToList()
                    : [];
                var priorityFields = rules.Contains(SlaScopeRuleType.Priority)
                    ? SlaScopeFacts.GetPriorityFields(group.Key, CoreHub.FieldManager)
                    : [];
                var tags = rules.Contains(SlaScopeRuleType.Tag) ? ReadTags(ids) : null;
                var data = CoreHub.ValueManager.GetData(ids, workflows.Select(x => x.FieldId).Concat(priorityFields));

                foreach (var @object in group)
                {
                    string Read(Guid fieldId) => data.GetValueOrDefault((@object.Id, fieldId));

                    var facts = SlaScopeFacts.Of(priorities, priorityFields.Select(Read), tags?[@object.Id] ?? []);
                    var status = SlaClock.ResolveStatus(workflows, CoreHub.WorkflowManager, Read);

                    foreach (var policy in agreements.Where(x => SlaScope.Applies(x, facts)))
                    {
                        foreach (var target in policy.Targets ?? [])
                        {
                            yield return (@object, new SlaTargetEvaluation(policy, target, SlaEvaluator.Evaluate(SlaClock.Derive(@object, policy, target, status, now), now)));
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Reads the tags of objects.
        /// </summary>
        /// <param name="objectIds">The ids of the objects.</param>
        /// <returns>The names of the tags by object.</returns>
        private static ILookup<Guid, string> ReadTags(IEnumerable<Guid> objectIds)
        {
            return objectIds
                .Chunk(TagChunkSize)
                .SelectMany(chunk => CoreHub.ObjectTagManager.GetTags(new Query<ObjectTag>().Where(x => chunk.Contains(x.ObjectId))))
                .ToLookup(x => x.ObjectId, x => x.Name);
        }
    }
}
