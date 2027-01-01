using KleeneStar.Core.WebRestApi;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using WebExpress.WebApp.WebIndex;
using WebExpress.WebCore;
using WebExpress.WebIndex.Queries;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Predicate;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The WQL predicates <c>isDone()</c>, true for every object whose workflow stands in a state
    /// of the category <em>Done</em>, and <c>isOpen()</c>, true for every other one.
    /// </summary>
    /// <remarks>
    /// What a state is called is up to each class, so a condition on the workflow field
    /// (<c>State = "Resolved"</c>) finds the finished work of one class only; the category of the
    /// state is what the boards and lists read the progress from
    /// (<see cref="ObjectBoardProjection.ResolveCategory(string, ObjectBoardClassContext, IReadOnlyDictionary{Guid, StatusCategory})"/>).
    /// An object without a workflow or without a state is open: nobody finished it.
    /// <para>
    /// The state is a stored value of the object, so a call is bound to the ids of the objects
    /// that are done, like <see cref="WqlWithin"/>; the ids narrow what the reader may see and
    /// reveal nothing else.
    /// </para>
    /// </remarks>
    public static class WqlState
    {
        /// <summary>
        /// The name of the predicate for unfinished objects.
        /// </summary>
        public const string Open = "isOpen";

        /// <summary>
        /// The name of the predicate for finished objects.
        /// </summary>
        public const string Done = "isDone";

        /// <summary>
        /// Gets the predicates.
        /// </summary>
        public static IReadOnlyList<IWqlPredicate<ObjectEntity>> Predicates { get; } =
        [
            new WqlPredicate<ObjectEntity>(Open, arguments => Bind(Open, arguments, false)),
            new WqlPredicate<ObjectEntity>(Done, arguments => Bind(Done, arguments, true))
        ];

        /// <summary>
        /// Registers the predicates with the index manager of the host. Without a host nothing is
        /// registered.
        /// </summary>
        public static void Register()
        {
            var indexManager = WebEx.ComponentHub?.GetComponentManager<IndexManager>();

            foreach (var predicate in Predicates)
            {
                indexManager?.RegisterWqlPredicate(predicate);
            }
        }

        /// <summary>
        /// Adds the predicates to a parser that does not know them yet.
        /// </summary>
        /// <param name="parser">The parser over objects.</param>
        public static void Apply(WqlParser<ObjectEntity> parser)
        {
            foreach (var predicate in Predicates.Where(x => !parser.PredicateNames.Contains(x.Name, StringComparer.OrdinalIgnoreCase)))
            {
                parser.RegisterPredicate(predicate);
            }
        }

        /// <summary>
        /// Returns the condition a predicate stands for, for a query that is not written in WQL.
        /// </summary>
        /// <param name="done"><see langword="true"/> for finished objects, <see langword="false"/>
        /// for unfinished ones.</param>
        /// <returns>The condition, bound to the states of this moment.</returns>
        public static Expression<Func<ObjectEntity, bool>> Condition(bool done)
        {
            var ids = DoneIds();

            return done
                ? x => ids.Contains(x.Id)
                : x => !ids.Contains(x.Id);
        }

        /// <summary>
        /// Binds a call, which takes no arguments.
        /// </summary>
        /// <param name="name">The name of the predicate.</param>
        /// <param name="arguments">The arguments.</param>
        /// <param name="done">Whether finished objects are asked for.</param>
        /// <returns>The condition.</returns>
        private static Expression<Func<ObjectEntity, bool>> Bind(string name, IReadOnlyList<object> arguments, bool done)
        {
            return arguments is { Count: > 0 }
                ? throw new ArgumentException($"{name} expects no argument.")
                : Condition(done);
        }

        /// <summary>
        /// Reads the objects whose state belongs to the category done.
        /// </summary>
        /// <returns>The ids of the objects.</returns>
        private static List<Guid> DoneIds()
        {
            var categories = CoreHub.StatusManager
                .GetStatusCategories(new Query<StatusCategory>())
                .ToDictionary(x => x.Id);
            var statuses = CoreHub.StatusManager
                .GetStatuses(new Query<Status>())
                .Where(x => x.State == StatusState.Active)
                .ToLookup(x => x.ClassId);

            // the workflow field of a class is its first one, as the boards read it
            var contexts = CoreHub.FieldManager
                .GetFields(new Query<Field>())
                .Where(x => x.FieldType == FieldType.Workflow && !x.Deprecated && x.State == FieldState.Active)
                .GroupBy(x => x.ClassId)
                .Select(x => new ObjectBoardClassContext { WorkflowField = x.First(), Statuses = [.. statuses[x.Key]] })
                .ToDictionary(x => x.WorkflowField.Id);

            if (contexts.Count == 0)
            {
                return [];
            }

            var fieldIds = contexts.Keys.ToList();

            // many objects share few states, so each stored value is judged once per field
            return [.. CoreHub.ValueManager
                .GetValues(new Query<Value>().Where(x => fieldIds.Contains(x.FieldId) && x.Data != null && x.Data != ""))
                .GroupBy(x => (x.FieldId, x.Data))
                .Where(x => IsDone(ObjectBoardProjection.ResolveCategory(x.Key.Data, contexts[x.Key.FieldId], categories)))
                .SelectMany(x => x)
                .Select(x => x.ObjectId)
                .Distinct()];
        }

        /// <summary>
        /// Returns whether a status category stands for finished work.
        /// </summary>
        /// <param name="category">The category, or <see langword="null"/>.</param>
        /// <returns><see langword="true"/> for the category done.</returns>
        private static bool IsDone(StatusCategory category)
        {
            return ObjectBoardProjection.Normalize(category?.Name) == "done";
        }
    }
}
