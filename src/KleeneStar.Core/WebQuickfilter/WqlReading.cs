using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using WebExpress.WebIndex;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// A WQL expression read once, for a view that holds its records in memory
    /// (<see cref="WqlFilter.Read{TIndexItem}"/>).
    /// </summary>
    /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
    /// <param name="condition">The condition, or null without one.</param>
    /// <param name="bound">Whether the condition answers for the moment it was read at.</param>
    /// <param name="ranking">The keys of the order by relevance; none for an expression that is not
    /// ordered by it.</param>
    public sealed class WqlReading<TIndexItem>(Expression<Func<TIndexItem, bool>> condition, bool bound,
        IReadOnlyList<(Expression<Func<TIndexItem, object>> KeySelector, bool Descending)> ranking)
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Gets the condition, or null when the expression is blank, has none or does not parse.
        /// </summary>
        public Expression<Func<TIndexItem, bool>> Condition { get; } = condition;

        /// <summary>
        /// Gets whether the condition holds what was read from the database, so it must not be
        /// kept.
        /// </summary>
        public bool IsBound { get; } = bound;

        /// <summary>
        /// Gets whether the expression orders by relevance, because it says so or because it
        /// searches a text and names no order.
        /// </summary>
        public bool IsRanked => ranking.Count > 0;

        /// <summary>
        /// Orders records by relevance.
        /// </summary>
        /// <param name="items">The records.</param>
        /// <returns>The ordered records; the records themselves where <see cref="IsRanked"/> is
        /// false.</returns>
        public IEnumerable<TIndexItem> Rank(IEnumerable<TIndexItem> items)
        {
            IOrderedEnumerable<TIndexItem> ordered = null;

            foreach (var (selector, descending) in ranking)
            {
                var read = selector.Compile();

                // a key that cannot be asked of a record counts as none, as a condition that
                // cannot does not match
                object Key(TIndexItem item)
                {
                    try
                    {
                        return read(item);
                    }
                    catch
                    {
                        return null;
                    }
                }

                ordered = (ordered, descending) switch
                {
                    (null, true) => items.OrderByDescending(Key),
                    (null, false) => items.OrderBy(Key),
                    (_, true) => ordered.ThenByDescending(Key),
                    _ => ordered.ThenBy(Key)
                };
            }

            return ordered ?? items;
        }
    }
}
