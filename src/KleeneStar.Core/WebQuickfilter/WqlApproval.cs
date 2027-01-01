using KleeneStar.Core.WebApproval;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebIndex;
using WebExpress.WebCore;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Predicate;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The WQL predicates over the approvals of an object: <c>approvalPending()</c>,
    /// <c>approvalAwaitingMe()</c>, <c>approvalOverdue()</c>, <c>approvalApproved()</c>,
    /// <c>approvalRejected()</c> and <c>approvalCancelled()</c> (<c>kleenestar.approval.md</c>).
    /// </summary>
    /// <remarks>
    /// Each takes the name of a policy as an optional argument, <c>approvalPending("CAB")</c>, and
    /// then asks about the approvals under that policy only. An approval is kept about an object,
    /// not on it, so a call is bound to the ids of the objects it holds for, like
    /// <see cref="WqlWithin"/>; the ids narrow what the reader may see and reveal nothing else.
    /// The account of <c>approvalAwaitingMe()</c> is the one acting when the statement runs, and
    /// nobody acting awaits nothing.
    /// </remarks>
    public static class WqlApproval
    {
        /// <summary>
        /// Gets the names of the predicates with the condition each asks for.
        /// </summary>
        public static IReadOnlyDictionary<string, ApprovalCondition> Names { get; } = new Dictionary<string, ApprovalCondition>(StringComparer.OrdinalIgnoreCase)
        {
            ["approvalPending"] = ApprovalCondition.Pending,
            ["approvalAwaitingMe"] = ApprovalCondition.Awaiting,
            ["approvalOverdue"] = ApprovalCondition.Overdue,
            ["approvalApproved"] = ApprovalCondition.Approved,
            ["approvalRejected"] = ApprovalCondition.Rejected,
            ["approvalCancelled"] = ApprovalCondition.Cancelled
        };

        /// <summary>
        /// Gets the predicates.
        /// </summary>
        public static IReadOnlyList<IWqlPredicate<ObjectEntity>> Predicates { get; } = [.. Names.Select(x => Create(x.Key, x.Value))];

        /// <summary>
        /// Registers the predicates with the index manager of the host. Without a host nothing is
        /// registered.
        /// </summary>
        public static void Register()
        {
            var manager = WebEx.ComponentHub?.GetComponentManager<IndexManager>();

            foreach (var predicate in Predicates)
            {
                manager?.RegisterWqlPredicate(predicate);
            }
        }

        /// <summary>
        /// Adds the predicates to a parser that does not know them yet.
        /// </summary>
        /// <param name="parser">The parser over objects.</param>
        public static void Apply(WqlParser<ObjectEntity> parser)
        {
            var known = parser.PredicateNames.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var predicate in Predicates.Where(x => !known.Contains(x.Name)))
            {
                parser.RegisterPredicate(predicate);
            }
        }

        /// <summary>
        /// Creates a predicate.
        /// </summary>
        /// <param name="name">The name it is called by.</param>
        /// <param name="condition">What it asks for.</param>
        /// <returns>The predicate.</returns>
        private static IWqlPredicate<ObjectEntity> Create(string name, ApprovalCondition condition)
        {
            return new WqlIdPredicate<ObjectEntity>(name, arguments =>
            {
                var policy = arguments is { Count: > 0 } ? arguments[0] as string : null;

                if (arguments is { Count: > 1 } || (arguments is { Count: 1 } && string.IsNullOrWhiteSpace(policy)))
                {
                    throw new ArgumentException($"{name} expects nothing or the name of one approval policy.");
                }

                return CoreHub.ApprovalManager.GetObjectIds(condition, policy?.Trim());
            });
        }
    }
}
