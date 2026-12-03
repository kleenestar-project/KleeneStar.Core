using System;

namespace KleeneStar.Core.WebHierarchy
{
    /// <summary>
    /// Builds and reads the context a hierarchy path is stored under.
    /// </summary>
    /// <remarks>
    /// A path belongs to a view (<see cref="Model.Entities.HierarchyPath.ViewKey"/>, such as the
    /// assets of a workspace) and is narrowed by a context: the workspace key, or the insight.
    /// A view shown in several tabs - each tab an <see cref="Model.Entities.ObjectView"/> or a
    /// tab of an insight - narrows it further by the tab, so a path defined in one tab is offered
    /// in that tab only: the context is then <c>{base}/{view id}</c>. A path stored under the
    /// base alone, as every path was before, is assigned to the first tab of its base at start
    /// (<see cref="WebManager.IHierarchyPathManager.AssignToTabs"/>). The base never contains
    /// the separator: a workspace key does not, an insight id is a guid.
    /// </remarks>
    public static class HierarchyPathContext
    {
        /// <summary>
        /// The query parameter naming the tab, which the table endpoints are already told for
        /// their column layout per tab; the chip lists the paths (<c>?arrange</c>) through the
        /// same address.
        /// </summary>
        public const string Parameter = "v";

        /// <summary>
        /// The separator between the base and the tab.
        /// </summary>
        private const char Separator = '/';

        /// <summary>
        /// Returns the context of a tab.
        /// </summary>
        /// <param name="baseContext">The workspace key or the insight id.</param>
        /// <param name="viewId">The id of the tab, or null for the base alone.</param>
        /// <returns>The context, or the base when no tab is named.</returns>
        public static string Of(string baseContext, string viewId)
        {
            viewId = viewId?.Trim();

            return string.IsNullOrWhiteSpace(baseContext) || string.IsNullOrWhiteSpace(viewId) || viewId == "null"
                ? baseContext
                : $"{baseContext}{Separator}{viewId}";
        }

        /// <summary>
        /// Returns the base of a context: the workspace key or the insight id, without the tab.
        /// </summary>
        /// <param name="contextKey">The context.</param>
        /// <returns>The base, or the context itself when it names no tab.</returns>
        public static string Base(string contextKey)
        {
            var index = contextKey?.IndexOf(Separator) ?? -1;

            return index < 0 ? contextKey : contextKey[..index];
        }

        /// <summary>
        /// Determines whether a context names a tab.
        /// </summary>
        /// <param name="contextKey">The context.</param>
        /// <returns>True when the context is narrowed by a tab.</returns>
        public static bool NamesTab(string contextKey)
        {
            return contextKey?.IndexOf(Separator) >= 0;
        }

        /// <summary>
        /// Determines whether a path stored under a context is offered in another one: only
        /// under the same context, so a tab offers its own paths and no other tab's.
        /// </summary>
        /// <param name="stored">The context the path is stored under.</param>
        /// <param name="requested">The context the paths are listed for.</param>
        /// <returns>True when the path is offered.</returns>
        public static bool Offers(string stored, string requested)
        {
            return string.Equals(stored ?? string.Empty, requested ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
    }
}
