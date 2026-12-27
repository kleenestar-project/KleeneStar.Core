using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Narrows objects by a term a user typed into a global search.
    /// </summary>
    internal static class ObjectTermFilter
    {
        /// <summary>
        /// Keeps the objects whose summary or key contains the term, ignoring case.
        /// </summary>
        /// <remarks>
        /// Both alternatives are one condition: <c>Or</c> on the query would also widen the
        /// filters applied before this one.
        /// </remarks>
        /// <param name="query">The query to narrow.</param>
        /// <param name="term">The term typed. Cannot be null.</param>
        /// <returns>The narrowed query.</returns>
        public static IQuery<Model.Entities.Object> Apply(IQuery<Model.Entities.Object> query, string term)
        {
            var lowered = term.Trim().ToLower();

            return query.Where(x => (x.Summary != null && x.Summary.ToLower().Contains(lowered))
                || (x.Key != null && x.Key.ToLower().Contains(lowered)));
        }
    }
}
