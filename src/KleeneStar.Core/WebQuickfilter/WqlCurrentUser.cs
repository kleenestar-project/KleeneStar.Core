using System;
using System.Collections.Generic;
using WebExpress.WebIndex;
using WebExpress.WebIndex.Wql.Function;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The WQL function <c>currentUser()</c>: the display name of the acting account, which
    /// compares with a person as the name does (<c>Assignee = currentUser()</c>, a user field
    /// <c>Owner = currentUser()</c>). Nobody acting, it is null and no person equals it
    /// (<see cref="WqlIdentityFunctions"/>).
    /// </summary>
    /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
    public sealed class WqlCurrentUser<TIndexItem> : WqlExpressionNodeFilterFunctionScalar<TIndexItem>
        where TIndexItem : IIndexItem
    {
        /// <summary>
        /// Returns the type of the computed value.
        /// </summary>
        public override Type ReturnType => typeof(string);

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        public WqlCurrentUser()
            : base(WqlIdentityFunctions.CurrentUser, 0, 0)
        {
        }

        /// <summary>
        /// Computes the display name of the acting account.
        /// </summary>
        /// <param name="arguments">No arguments.</param>
        /// <returns>The name, or <see langword="null"/> when nobody acts.</returns>
        protected override object Evaluate(IReadOnlyList<object> arguments)
        {
            return WqlIdentityFunctions.CurrentUserName();
        }
    }
}
