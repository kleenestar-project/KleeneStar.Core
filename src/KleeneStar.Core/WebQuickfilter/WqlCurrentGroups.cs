using System.Collections.Generic;
using WebExpress.WebIndex;
using WebExpress.WebIndex.Wql.Function;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The WQL function <c>currentGroups()</c>: the names of the groups of the acting account,
    /// a set that stands after <c>in</c> and <c>not in</c> (<c>Team in currentGroups()</c>,
    /// <c>Team in ("Ops", currentGroups())</c>). The built-in groups of implicit membership are
    /// among them; nobody acting, the anonymous group alone (<see cref="WqlIdentityFunctions"/>).
    /// </summary>
    /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
    public sealed class WqlCurrentGroups<TIndexItem> : WqlExpressionNodeFilterFunctionSet<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public WqlCurrentGroups()
            : base(WqlIdentityFunctions.CurrentGroups, 0, 0)
        {
        }

        /// <summary>
        /// Computes the names of the groups of the acting account.
        /// </summary>
        /// <param name="arguments">No arguments.</param>
        /// <returns>The names.</returns>
        protected override IEnumerable<object> EvaluateSet(IReadOnlyList<object> arguments)
        {
            return WqlIdentityFunctions.CurrentGroupNames();
        }
    }
}
