using KleeneStar.Core.WebHierarchy;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebCore.WebPlugin;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The relationships a hierarchy path can nest by, collected from the plugins by WebExpress's
    /// <see cref="PluginTypeCatalog{TItem}"/>: every <b>public sealed</b> <see cref="IHierarchyRule"/>
    /// with a public parameterless constructor; the core ships class structure, inheritance,
    /// object hierarchy and object links (<c>WebHierarchy/Rules</c>).
    /// </summary>
    /// <remarks>
    /// A rule with a blank key is skipped. A stored path naming a rule no plugin offers any more
    /// keeps the rule in its document and leaves it out of the tree. Without a host (tests, calls
    /// before the hub is set) <see cref="CoreHub.HierarchyRuleManager"/> answers from a detached
    /// manager that knows the core's rules.
    /// </remarks>
    public sealed class HierarchyRuleManager : IHierarchyRuleManager
    {
        private readonly PluginTypeCatalog<IHierarchyRule> _catalog = new(x => Normalize(x.Key));

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub, or <see langword="null"/> without a host.</param>
        /// <param name="httpServerContext">The HTTP server context, or <see langword="null"/>.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private HierarchyRuleManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            if (componentHub?.PluginManager is not null)
            {
                _catalog.Attach(componentHub, httpServerContext);
            }
            else
            {
                _catalog.Collect(typeof(HierarchyRuleManager).Assembly);
            }
        }

        /// <summary>
        /// Creates a manager outside a host, for <see cref="CoreHub"/> before or without one.
        /// </summary>
        /// <returns>A manager knowing the core's rules.</returns>
        internal static HierarchyRuleManager CreateDetached()
        {
            return new HierarchyRuleManager(null, null);
        }

        /// <summary>
        /// Gets a number that changes whenever the set of rules changes.
        /// </summary>
        public long Version => _catalog.Version;

        /// <summary>
        /// Gets the rules ordered by <see cref="IHierarchyRule.Order"/>, then key.
        /// </summary>
        public IEnumerable<IHierarchyRule> Rules => [.. _catalog.Items
            .OrderBy(x => x.Order)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)];

        /// <summary>
        /// Registers a rule that is no type of a plugin (a test's stand-in). A rule class of a
        /// plugin is found without this call.
        /// </summary>
        /// <param name="rule">The rule.</param>
        public void Register(IHierarchyRule rule)
        {
            ArgumentNullException.ThrowIfNull(rule);

            if (Normalize(rule.Key) is null)
            {
                throw new ArgumentException("A hierarchy rule must carry a key.", nameof(rule));
            }

            _catalog.Register(rule);
        }

        /// <summary>
        /// Removes a registered rule.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns><see langword="true"/> when a rule was removed.</returns>
        public bool Unregister(string key)
        {
            var normalized = Normalize(key);

            return normalized is not null && _catalog.Unregister(normalized);
        }

        /// <summary>
        /// Returns the rule of a key, ignoring case and surrounding blanks.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The rule, or <see langword="null"/>.</returns>
        public IHierarchyRule Get(string key)
        {
            var normalized = Normalize(key);

            return normalized is null ? null : _catalog.Find(normalized);
        }

        /// <summary>
        /// Returns the key a rule is filed under: trimmed and lower-cased, or
        /// <see langword="null"/> for a blank key.
        /// </summary>
        /// <param name="key">The key. May be null.</param>
        /// <returns>The normalized key, or <see langword="null"/>.</returns>
        public static string Normalize(string key)
        {
            return string.IsNullOrWhiteSpace(key) ? null : key.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Stops following the plugins.
        /// </summary>
        public void Dispose()
        {
            _catalog.Dispose();
        }
    }
}
