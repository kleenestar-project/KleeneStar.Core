using KleeneStar.Core.WebRestApi;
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
    /// The WQL predicate <c>hasLabel("network")</c>, true for every object that carries the label,
    /// or one of several: <c>hasLabel("network", "server")</c>.
    /// </summary>
    /// <remarks>
    /// Labels are kept beside the object, not on it, so a call is bound to the ids of the objects
    /// it holds for, like <see cref="WqlWithin"/>; the ids narrow what the reader may see and
    /// reveal nothing else. Labels are compared without regard to case.
    /// </remarks>
    public static class WqlLabel
    {
        /// <summary>
        /// The name of the predicate.
        /// </summary>
        public const string Name = "hasLabel";

        /// <summary>
        /// Gets the predicate.
        /// </summary>
        public static IWqlPredicate<ObjectEntity> Predicate { get; } = new WqlIdPredicate<ObjectEntity>(Name, Bind);

        /// <summary>
        /// Registers the predicate with the index manager of the host. Without a host nothing is
        /// registered.
        /// </summary>
        public static void Register()
        {
            WebEx.ComponentHub?.GetComponentManager<IndexManager>()?.RegisterWqlPredicate(Predicate);
        }

        /// <summary>
        /// Adds the predicate to a parser that does not know it yet.
        /// </summary>
        /// <param name="parser">The parser over objects.</param>
        public static void Apply(WqlParser<ObjectEntity> parser)
        {
            if (!parser.PredicateNames.Contains(Name, StringComparer.OrdinalIgnoreCase))
            {
                parser.RegisterPredicate(Predicate);
            }
        }

        /// <summary>
        /// Writes the condition that finds the objects of a workspace carrying a label.
        /// </summary>
        /// <param name="label">The label.</param>
        /// <param name="workspaceKey">The key of the workspace, or <see langword="null"/> for every one.</param>
        /// <returns>The WQL expression.</returns>
        public static string Condition(string label, string workspaceKey = null)
        {
            var condition = $"{Name}({Quote(label)})";

            return string.IsNullOrWhiteSpace(workspaceKey) ? condition : $"{condition} and Workspace.Key = {Quote(workspaceKey)}";
        }

        /// <summary>
        /// Writes the condition that finds the objects carrying a label among those a statement
        /// selects.
        /// </summary>
        /// <param name="label">The label.</param>
        /// <param name="statement">The statement; its order and its paging are left out.</param>
        /// <returns>The WQL expression.</returns>
        public static string Condition(string label, IWqlStatement<ObjectEntity> statement)
        {
            var condition = $"{Name}({Quote(label)})";

            return statement?.Filter is { } filter ? $"{condition} and ({filter})" : condition;
        }

        /// <summary>
        /// Returns the labels an argument can be completed to, as far as they are on an object
        /// the reader may read.
        /// </summary>
        /// <param name="prefix">What is written already.</param>
        /// <param name="max">The most labels.</param>
        /// <returns>The labels in alphabetical order.</returns>
        public static IEnumerable<string> Suggest(string prefix, int max = 20)
        {
            return ObjectLabels.Read(null, prefix).Take(max).Select(x => x.Name);
        }

        /// <summary>
        /// Finds the objects of a call.
        /// </summary>
        /// <param name="arguments">The arguments.</param>
        /// <returns>The ids of the objects.</returns>
        private static IEnumerable<Guid> Bind(IReadOnlyList<object> arguments)
        {
            if (arguments is not { Count: > 0 } || arguments.Any(x => x is not string text || string.IsNullOrWhiteSpace(text)))
            {
                throw new ArgumentException($"{Name} expects one or more labels as strings.");
            }

            var names = arguments.Select(x => ObjectTag.Normalize((string)x)).Distinct().ToList();

            return [.. CoreHub.ObjectTagManager
                .GetTags(new Query<ObjectTag>().Where(x => names.Contains(x.Name.ToLower())))
                .Select(x => x.ObjectId)
                .Distinct()];
        }

        /// <summary>
        /// Writes a text as a WQL literal, in which a quote is written twice.
        /// </summary>
        /// <param name="value">The text.</param>
        /// <returns>The literal.</returns>
        private static string Quote(string value)
        {
            return "\"" + value?.Replace("\"", "\"\"") + "\"";
        }
    }
}
