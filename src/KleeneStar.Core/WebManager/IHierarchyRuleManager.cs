using KleeneStar.Core.WebHierarchy;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The relationships a hierarchy path can nest by (<see cref="IHierarchyRule"/>).
    /// </summary>
    public interface IHierarchyRuleManager : IComponentManager
    {
        /// <summary>
        /// Gets a number that changes whenever the set of rules changes.
        /// </summary>
        long Version { get; }

        /// <summary>
        /// Gets the rules ordered by <see cref="IHierarchyRule.Order"/>, then key.
        /// </summary>
        IEnumerable<IHierarchyRule> Rules { get; }

        /// <summary>
        /// Registers a rule that is no type of a plugin (a test's stand-in). A rule class of a
        /// plugin is found without this call.
        /// </summary>
        /// <param name="rule">The rule.</param>
        void Register(IHierarchyRule rule);

        /// <summary>
        /// Removes a registered rule.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns><see langword="true"/> when a rule was removed.</returns>
        bool Unregister(string key);

        /// <summary>
        /// Returns the rule of a key, ignoring case and surrounding blanks.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The rule, or <see langword="null"/>.</returns>
        IHierarchyRule Get(string key);
    }
}
