using KleeneStar.Core.WebManager;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebIndex;
using WebExpress.WebIndex.Wql;

namespace KleeneStar.Core.WebQuickfilter
{
    /// <summary>
    /// The WQL functions of the acting account: <c>currentUser()</c>, its display name
    /// (<see cref="WqlCurrentUser{TIndexItem}"/>), and <c>currentGroups()</c>, the names of its
    /// groups (<see cref="WqlCurrentGroups{TIndexItem}"/>), as in <c>Assignee = currentUser()</c>
    /// or <c>Team in currentGroups()</c> (<c>kleenestar.search.md</c>).
    /// </summary>
    /// <remarks>
    /// The account is the one <see cref="ISessionManager.GetCurrentIdentityId"/> answers when the
    /// query runs: the caller of the request, or the identity of a
    /// <see cref="ISessionManager.BeginIdentity"/> scope (an automation rule). The groups are
    /// read through the stored account, as the permissions read them
    /// (<see cref="PermissionManager.GroupsOf"/>). <see cref="Register"/> registers both
    /// functions with the index manager of the host as open generic types, so every parser it
    /// creates knows them; <see cref="Apply{TIndexItem}"/> adds them to a parser without host.
    /// </remarks>
    public static class WqlIdentityFunctions
    {
        /// <summary>
        /// The name of the function of the account.
        /// </summary>
        public const string CurrentUser = "currentUser";

        /// <summary>
        /// The name of the function of the groups.
        /// </summary>
        public const string CurrentGroups = "currentGroups";

        /// <summary>
        /// Registers the functions with the index manager of the host. Without a host nothing
        /// is registered.
        /// </summary>
        public static void Register()
        {
            var indexManager = WebEx.ComponentHub?.GetComponentManager<WebExpress.WebApp.WebIndex.IndexManager>();

            indexManager?.RegisterWqlFunction(typeof(WqlCurrentUser<>));
            indexManager?.RegisterWqlFunction(typeof(WqlCurrentGroups<>));
        }

        /// <summary>
        /// Adds the functions to a parser that does not know them yet.
        /// </summary>
        /// <typeparam name="TIndexItem">The type the expression is written against.</typeparam>
        /// <param name="parser">The parser.</param>
        public static void Apply<TIndexItem>(WqlParser<TIndexItem> parser)
            where TIndexItem : IIndexItem
        {
            if (parser is null)
            {
                return;
            }

            if (!parser.FunctionNames.Contains(CurrentUser, StringComparer.OrdinalIgnoreCase))
            {
                parser.RegisterFunction<WqlCurrentUser<TIndexItem>>();
            }

            if (!parser.FunctionNames.Contains(CurrentGroups, StringComparer.OrdinalIgnoreCase))
            {
                parser.RegisterFunction<WqlCurrentGroups<TIndexItem>>();
            }
        }

        /// <summary>
        /// Returns the display name of the acting account.
        /// </summary>
        /// <returns>The name, or <see langword="null"/> when nobody acts.</returns>
        public static string CurrentUserName()
        {
            var identityId = CurrentIdentityId();
            var identity = identityId == Guid.Empty ? null : CoreHub.IdentityManager?.GetIdentity(identityId);

            return string.IsNullOrWhiteSpace(identity?.Name) ? null : identity.Name;
        }

        /// <summary>
        /// Returns the names of the groups of the acting account: the active groups it is a
        /// member of and the built-in groups of implicit membership (signed-in users, anonymous).
        /// </summary>
        /// <returns>The names; for nobody the anonymous group only.</returns>
        public static IReadOnlyList<string> CurrentGroupNames()
        {
            var groups = PermissionManager.GroupsOf(CurrentIdentityId());

            return [.. groups
                .Select(x => CoreHub.GroupManager?.GetGroup(x)?.Name)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        /// <summary>
        /// Returns the acting account.
        /// </summary>
        /// <returns>The id, or <see cref="Guid.Empty"/> for nobody.</returns>
        private static Guid CurrentIdentityId()
        {
            try
            {
                return CoreHub.SessionManager?.GetCurrentIdentityId(null) ?? Guid.Empty;
            }
            catch (InvalidOperationException)
            {
                // without a host (a test without managers) nobody acts
                return Guid.Empty;
            }
        }
    }
}
