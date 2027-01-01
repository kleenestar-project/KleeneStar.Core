using System;
using System.Linq;
using System.Linq.Expressions;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebPermission
{
    /// <summary>
    /// Keeps a condition or an ordering from telling something of an object the caller may not
    /// read: an object reached from another one, such as the parent in <c>Parent.Key = "X-1"</c>,
    /// counts as absent unless it is readable itself.
    /// </summary>
    /// <remarks>
    /// WQL asks of every object on a path whether it is there before it reads it
    /// (<c>x.Parent == null ? null : x.Parent.Key</c>). The guard widens that question to
    /// "absent or not readable", with the very predicates the reads of objects are narrowed by
    /// (<see cref="Restrict"/>), so both always agree. A comparison of the id of the reference
    /// is left alone; a statement cannot name it.
    /// </remarks>
    public static class ObjectReferenceGuard
    {
        /// <summary>
        /// Narrows a query to the objects the caller may read by their grants and clearance, and
        /// guards what its conditions and orderings reach.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <returns>The narrowed query.</returns>
        public static IQuery<ObjectEntity> Restrict(IQuery<ObjectEntity> query)
        {
            return query is null ? null : Narrow(Guard(query));
        }

        /// <summary>
        /// Guards what an expression reaches.
        /// </summary>
        /// <typeparam name="TExpression">The type of the expression.</typeparam>
        /// <param name="expression">The expression.</param>
        /// <returns>The guarded expression; the expression itself where nothing narrows.</returns>
        public static TExpression Guard<TExpression>(TExpression expression)
            where TExpression : Expression
        {
            return Reaches(expression) && Predicates() is { Length: > 0 } predicates
                ? (TExpression)new Visitor(predicates).Visit(expression)
                : expression;
        }

        /// <summary>
        /// Returns whether an expression reaches an object from another one, so that its answer
        /// depends on what the caller may read.
        /// </summary>
        /// <param name="expression">The expression.</param>
        /// <returns>True if it does.</returns>
        public static bool Reaches(Expression expression)
        {
            var visitor = new Visitor([]);

            visitor.Visit(expression);

            return visitor.Found;
        }

        /// <summary>
        /// Guards the conditions and the orderings of a query.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <returns>The guarded query; the query itself where it reaches no other object.</returns>
        private static IQuery<ObjectEntity> Guard(IQuery<ObjectEntity> query)
        {
            if (!query.Filters.Any(Reaches) && !query.OrderBys.Any(x => Reaches(x.KeySelector)))
            {
                return query;
            }

            if (Predicates() is not { Length: > 0 } predicates)
            {
                return query;
            }

            var visitor = new Visitor(predicates);
            var guarded = new Query<ObjectEntity>().Where([.. query.Filters.Select(x => (Expression<Func<ObjectEntity, bool>>)visitor.Visit(x))]);
            var first = true;

            foreach (var (selector, descending) in query.OrderBys)
            {
                var key = (Expression<Func<ObjectEntity, object>>)visitor.Visit(selector);

                guarded = (first, descending) switch
                {
                    (true, false) => guarded.OrderByAsc(key),
                    (true, true) => guarded.OrderByDesc(key),
                    (false, false) => guarded.ThenByAsc(key),
                    _ => guarded.ThenByDesc(key)
                };
                first = false;
            }

            guarded = query.Skip is { } skip ? guarded.WithSkip(skip) : guarded;

            return query.Take is { } take ? guarded.WithTake(take) : guarded;
        }

        /// <summary>
        /// Narrows a query by the grants and the clearance of the caller.
        /// </summary>
        /// <param name="query">The query.</param>
        /// <returns>The narrowed query.</returns>
        private static IQuery<ObjectEntity> Narrow(IQuery<ObjectEntity> query)
        {
            query = ContentVisibility.Restrict(query);

            // the request is not threaded through the managers, and the session manager answers
            // the current identity without one
            return CoreHub.SecurityLevelManager is { } levels
                ? levels.Restrict(query, CoreHub.SessionManager?.GetCurrentIdentityId(null) ?? Guid.Empty)
                : query;
        }

        /// <summary>
        /// Returns the predicates a readable object meets.
        /// </summary>
        /// <returns>The predicates; none where nothing narrows.</returns>
        private static Expression<Func<ObjectEntity, bool>>[] Predicates()
        {
            return [.. Narrow(new Query<ObjectEntity>()).Filters];
        }

        /// <summary>
        /// Widens the question whether an object is absent to whether it is readable.
        /// </summary>
        /// <param name="predicates">The predicates a readable object meets.</param>
        private sealed class Visitor(Expression<Func<ObjectEntity, bool>>[] predicates) : ExpressionVisitor
        {
            /// <summary>
            /// Gets whether an object reached from another one was met.
            /// </summary>
            public bool Found { get; private set; }

            /// <summary>
            /// Visits a comparison.
            /// </summary>
            /// <param name="node">The comparison.</param>
            /// <returns>The comparison, widened where it asks whether an object is absent.</returns>
            protected override Expression VisitBinary(BinaryExpression node)
            {
                var visited = base.VisitBinary(node);

                if (visited is not BinaryExpression { NodeType: ExpressionType.Equal or ExpressionType.NotEqual } comparison)
                {
                    return visited;
                }

                var target = IsNull(comparison.Right) ? comparison.Left : IsNull(comparison.Left) ? comparison.Right : null;

                if (target is null or ParameterExpression || target.Type != typeof(ObjectEntity))
                {
                    return visited;
                }

                Found = true;

                return predicates.Aggregate((Expression)comparison, (result, predicate) =>
                {
                    var readable = new Replacement(predicate.Parameters[0], target).Visit(predicate.Body);

                    return comparison.NodeType == ExpressionType.Equal
                        ? Expression.OrElse(result, Expression.Not(readable))
                        : Expression.AndAlso(result, readable);
                });
            }

            /// <summary>
            /// Returns whether an expression is the constant null.
            /// </summary>
            /// <param name="node">The expression.</param>
            /// <returns>True if it is.</returns>
            private static bool IsNull(Expression node)
            {
                return node is ConstantExpression { Value: null };
            }
        }

        /// <summary>
        /// Puts an expression in the place of a parameter.
        /// </summary>
        /// <param name="parameter">The parameter.</param>
        /// <param name="target">The expression.</param>
        private sealed class Replacement(ParameterExpression parameter, Expression target) : ExpressionVisitor
        {
            /// <summary>
            /// Visits a parameter.
            /// </summary>
            /// <param name="node">The parameter.</param>
            /// <returns>The expression in its place.</returns>
            protected override Expression VisitParameter(ParameterExpression node)
            {
                return node == parameter ? target : node;
            }
        }
    }
}
