using KleeneStar.Core.WebPermission;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using WebExpress.WebCore;
using WebExpress.WebCore.Internationalization;
using WebExpress.WebIndex;
using WebExpress.WebIndex.Wql;
using WebExpress.WebIndex.Wql.Condition;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// Turns a stored WQL expression into a condition a query or a sequence can be narrowed by.
    /// </summary>
    /// <remarks>
    /// The statement's own <c>ToQuery</c> starts from an empty query and would drop everything
    /// applied so far, so only its filter condition is taken and left to the caller to add to
    /// whatever it is already narrowing. The same compiled condition serves both a query (where
    /// the store evaluates it) and a materialized sequence (where views that compose their rows
    /// from several sources evaluate it in memory), so the two never disagree about what an
    /// expression means.
    /// </remarks>
    public static class WqlFilter
    {
        /// <summary>
        /// Compiles a WQL expression into a condition.
        /// </summary>
        /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
        /// <param name="wql">The expression to compile.</param>
        /// <returns>
        /// The condition, or <see langword="null"/> when the expression is empty, carries no
        /// filter, or no longer parses - a stored expression that went bad must not take the
        /// whole view down.
        /// </returns>
        public static Expression<Func<TIndexItem, bool>> Compile<TIndexItem>(string wql)
            where TIndexItem : IIndexItem
        {
            return Compile<TIndexItem>(wql, out _);
        }

        /// <summary>
        /// Compiles a WQL expression into a condition and tells whether it may be kept.
        /// </summary>
        /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
        /// <param name="wql">The expression to compile.</param>
        /// <param name="bound">
        /// Whether the condition holds what was read from the database while it was compiled: the
        /// ids of a predicate (<c>within</c>, <c>linkedTo</c>, <c>approvalPending</c>), of a
        /// condition on former values (<c>was</c>, <c>changed</c>) or of the
        /// objects a field condition selects, or what the reader may read of another object
        /// (<c>Parent.Key</c>, <see cref="ObjectReferenceGuard"/>). Such a condition answers for the moment it was
        /// compiled at and must not be cached.
        /// </param>
        /// <returns>The condition, or <see langword="null"/> as <see cref="Compile{TIndexItem}(string)"/> answers it.</returns>
        public static Expression<Func<TIndexItem, bool>> Compile<TIndexItem>(string wql, out bool bound)
            where TIndexItem : IIndexItem
        {
            var reading = Read<TIndexItem>(wql);

            bound = reading.IsBound;

            return reading.Condition;
        }

        /// <summary>
        /// Reads a WQL expression once for a view that narrows a materialized sequence and orders
        /// it by relevance: the search in all texts of the objects is run while an expression is
        /// read, so reading it twice would run it twice.
        /// </summary>
        /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
        /// <param name="wql">The expression.</param>
        /// <returns>The reading, never null; without a condition as <see cref="Compile{TIndexItem}(string)"/> answers it.</returns>
        public static WqlReading<TIndexItem> Read<TIndexItem>(string wql)
            where TIndexItem : IIndexItem
        {
            if (string.IsNullOrWhiteSpace(wql))
            {
                return new WqlReading<TIndexItem>(null, false, []);
            }

            try
            {
                var statement = WqlWithin.CreateParser<TIndexItem>().Parse(wql);

                if (statement is null || statement.HasErrors || statement.Filter is null)
                {
                    // a predicate may refuse today what it knows tomorrow, such as a link type
                    return new WqlReading<TIndexItem>(null, true, []);
                }

                var param = Expression.Parameter(typeof(TIndexItem), "x");
                var body = statement.Filter.ToExpression(param);

                return new WqlReading<TIndexItem>
                (
                    Expression.Lambda<Func<TIndexItem, bool>>(ObjectReferenceGuard.Guard(body), param),
                    // a condition on another object, such as the parent, answers for one reader
                    IsBound(statement.Filter) || ObjectReferenceGuard.Reaches(body),
                    statement.IsRanked
                        ? [.. statement.ToQuery().OrderBys.Select(x => (ObjectReferenceGuard.Guard(x.KeySelector), x.Descending))]
                        : []
                );
            }
            catch
            {
                // a lookup that failed once may succeed the next time
                return new WqlReading<TIndexItem>(null, true, []);
            }
        }

        /// <summary>
        /// Determines whether a filter holds ids read when it was compiled.
        /// </summary>
        /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
        /// <param name="filter">The filter.</param>
        /// <returns>True if a condition in it is a predicate or resolves an attribute.</returns>
        private static bool IsBound<TIndexItem>(WqlExpressionNodeFilter<TIndexItem> filter)
            where TIndexItem : IIndexItem
        {
            return filter switch
            {
                null => false,
                WqlExpressionNodeFilterBinary<TIndexItem> binary => IsBound(binary.LeftFilter) || IsBound(binary.RightFilter),
                WqlExpressionNodeFilterNot<TIndexItem> not => IsBound(not.NegatedFilter),
                _ => filter.Condition is WqlExpressionNodeFilterConditionPredicate<TIndexItem> or IWqlHistoryCondition<TIndexItem>
                    || filter.Condition?.Attribute?.Registered is IWqlResolvedAttribute<TIndexItem>
            };
        }

        /// <summary>
        /// Checks whether a WQL expression can be evaluated against a type, so a surface that
        /// stores one can refuse a broken expression at the moment it is written rather than
        /// silently ignoring it on every read.
        /// </summary>
        /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
        /// <param name="wql">The expression to check; blank is valid and means no filter.</param>
        /// <param name="error">The reason when it is not.</param>
        /// <param name="conditionRequired">Whether an expression that only orders is refused, as it
        /// is where the expression is a filter and the surface has an order of its own.</param>
        /// <returns><see langword="true"/> when the expression is empty or compiles.</returns>
        public static bool TryValidate<TIndexItem>(string wql, out string error, bool conditionRequired = true)
            where TIndexItem : IIndexItem
        {
            error = null;

            if (string.IsNullOrWhiteSpace(wql))
            {
                return true;
            }

            try
            {
                var statement = WqlWithin.CreateParser<TIndexItem>().Parse(wql);

                if (statement is null)
                {
                    error = "The filter could not be parsed.";

                    return false;
                }

                if (statement.HasErrors)
                {
                    // the parser names its reason by an internationalization key
                    error = Reason(statement.Error);
                    error = string.IsNullOrWhiteSpace(error) ? "The filter could not be parsed." : error;

                    return false;
                }

                if (statement.Filter is null)
                {
                    error = conditionRequired ? "The filter carries no condition." : null;

                    return !conditionRequired;
                }

                // an expression that parses can still name what the type does not have; the
                // translation is where that surfaces
                var param = Expression.Parameter(typeof(TIndexItem), "x");
                var body = statement.Filter.ToExpression(param);

                Expression.Lambda<Func<TIndexItem, bool>>(body, param).Compile();

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;

                return false;
            }
        }

        /// <summary>
        /// Returns the reason a statement is refused for, in the language of the caller.
        /// </summary>
        /// <param name="error">The error of the statement.</param>
        /// <returns>The text; the key itself without a host.</returns>
        private static string Reason(WqlExpressionError error)
        {
            if (string.IsNullOrWhiteSpace(error?.Message))
            {
                return null;
            }

            return WebEx.CurrentRequest is { } request
                ? I18N.Translate(request, error.Message, [.. error.Arguments])
                : I18N.Translate(error.Message, [.. error.Arguments]);
        }

        /// <summary>
        /// Narrows a materialized sequence by a WQL expression.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the items.</typeparam>
        /// <param name="wql">The expression, or blank for no narrowing.</param>
        /// <param name="items">The sequence to narrow.</param>
        /// <returns>The narrowed sequence; the sequence itself when the expression yields no condition.</returns>
        public static IEnumerable<TIndexItem> Apply<TIndexItem>(string wql, IEnumerable<TIndexItem> items)
            where TIndexItem : IIndexItem
        {
            return Apply(Compile<TIndexItem>(wql), items);
        }

        /// <summary>
        /// Narrows a materialized sequence by a condition compiled with <see cref="Compile"/>.
        /// </summary>
        /// <typeparam name="TIndexItem">The type of the items.</typeparam>
        /// <param name="predicate">The condition, or <see langword="null"/> for no narrowing.</param>
        /// <param name="items">The sequence to narrow.</param>
        /// <returns>The narrowed sequence; the sequence itself without a condition.</returns>
        public static IEnumerable<TIndexItem> Apply<TIndexItem>(Expression<Func<TIndexItem, bool>> predicate, IEnumerable<TIndexItem> items)
            where TIndexItem : IIndexItem
        {
            if (predicate is null)
            {
                return items;
            }

            var compiled = predicate.Compile();

            // an item the condition cannot be asked of - a text operator on an attribute that
            // is null, say - does not match; it must not take the whole sequence down
            return items.Where(x =>
            {
                try
                {
                    return compiled(x);
                }
                catch
                {
                    return false;
                }
            });
        }
    }
}
