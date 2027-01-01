using KleeneStar.Core.WebManager;
using KleeneStar.Core.WebPermission;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebIndex;
using WebExpress.WebCore;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Predicate;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The WQL predicates over the service levels of an object: <c>hasSla()</c>,
    /// <c>slaBreached()</c>, <c>slaAtRisk()</c>, <c>slaPaused()</c> and <c>slaMet()</c>
    /// (<c>kleenestar.sla.md</c>).
    /// </summary>
    /// <remarks>
    /// Each takes the name of a policy or of a target as an optional argument,
    /// <c>slaBreached("First response")</c>, and then asks about these targets only. An object held
    /// to several targets meets a condition when one of them does. The clocks are derived, not
    /// stored, so a call is bound to the ids of the objects it holds for at the moment the
    /// statement runs, like <see cref="WqlWithin"/>; the ids narrow what the reader may see and
    /// reveal nothing else.
    /// </remarks>
    public static class WqlSla
    {
        /// <summary>
        /// Gets the names of the predicates with the condition each asks for.
        /// </summary>
        public static IReadOnlyDictionary<string, SlaCondition> Names { get; } = new Dictionary<string, SlaCondition>(StringComparer.OrdinalIgnoreCase)
        {
            ["hasSla"] = SlaCondition.Any,
            ["slaBreached"] = SlaCondition.Breached,
            ["slaAtRisk"] = SlaCondition.AtRisk,
            ["slaPaused"] = SlaCondition.Paused,
            ["slaMet"] = SlaCondition.Met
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
        /// Returns the names an argument can be completed to: the active policies and their
        /// targets, as far as the reader may read objects of their class.
        /// </summary>
        /// <param name="prefix">What is written already.</param>
        /// <param name="max">The most names.</param>
        /// <returns>The names in alphabetical order.</returns>
        public static IEnumerable<string> Suggest(string prefix, int max = 20)
        {
            return CoreHub.SlaManager
                .GetSlas(new Query<SlaPolicy>().Where(x => x.State == SlaPolicyState.Active))
                .Where(x => x.Targets is { Count: > 0 } && ContentVisibility.MayReadObjectsOf(x.ClassId))
                .SelectMany(x => x.Targets.Select(target => target.Name).Prepend(x.Name))
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Where(x => x.StartsWith((prefix ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .Take(max);
        }

        /// <summary>
        /// Creates a predicate.
        /// </summary>
        /// <param name="name">The name it is called by.</param>
        /// <param name="condition">What it asks for.</param>
        /// <returns>The predicate.</returns>
        private static IWqlPredicate<ObjectEntity> Create(string name, SlaCondition condition)
        {
            return new WqlIdPredicate<ObjectEntity>(name, arguments =>
            {
                var agreement = arguments is { Count: > 0 } ? arguments[0] as string : null;

                if (arguments is { Count: > 1 } || (arguments is { Count: 1 } && string.IsNullOrWhiteSpace(agreement)))
                {
                    throw new ArgumentException($"{name} expects nothing or the name of one service level policy or target.");
                }

                return CoreHub.SlaManager.GetObjectIds(condition, agreement?.Trim());
            });
        }
    }
}
