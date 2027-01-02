using KleeneStar.Core.WebWorkflow;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebCore.WebPlugin;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The shared half of the three rule registries: the catalog, the ordering, the version
    /// the pickers watch, and the normalization of a key.
    /// </summary>
    /// <remarks>
    /// The three managers differ in what they hold and in nothing else, so they share this base
    /// rather than repeating it - a divergence between them would show up as a rule that can be
    /// registered but not resolved, and only under one of the three.
    /// <para>
    /// The rules are collected from the plugins by WebExpress's
    /// <see cref="PluginTypeCatalog{TItem}"/>: every <b>public sealed</b> class implementing the
    /// contract with a public parameterless constructor. They come with their plugin and go with
    /// it. Without a host (tests) the manager knows the rules of the core.
    /// </para>
    /// </remarks>
    /// <typeparam name="TRule">The kind of rule the registry holds.</typeparam>
    public abstract class WorkflowRuleManagerBase<TRule> : IWorkflowRuleManager<TRule>
        where TRule : class, IWorkflowRule
    {
        private readonly PluginTypeCatalog<TRule> _catalog = new(x => Normalize(x.Key));

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="componentHub">The component hub, or <see langword="null"/> without a host.</param>
        /// <param name="httpServerContext">The HTTP server context, or <see langword="null"/>.</param>
        protected WorkflowRuleManagerBase(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            if (componentHub?.PluginManager is not null)
            {
                _catalog.Attach(componentHub, httpServerContext);
            }
            else
            {
                _catalog.Collect(typeof(WorkflowRuleManagerBase<TRule>).Assembly);
            }
        }

        /// <summary>
        /// Gets a number that changes whenever the set of registered rules does.
        /// </summary>
        public int Version => unchecked((int)_catalog.Version);

        /// <summary>
        /// Gets the registered rules, ordered by their display order and then by key.
        /// </summary>
        public IEnumerable<TRule> Rules => [.. _catalog.Items
            .OrderBy(x => x.Order)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)];

        /// <summary>
        /// Registers a rule that is no type of a plugin (a test's stand-in). A rule class of a
        /// plugin is found without this call.
        /// </summary>
        /// <param name="rule">The rule to register.</param>
        public void Register(TRule rule)
        {
            ArgumentNullException.ThrowIfNull(rule);

            if (Normalize(rule.Key) is null)
            {
                throw new ArgumentException("A workflow rule must carry a key.", nameof(rule));
            }

            _catalog.Register(rule);
        }

        /// <summary>
        /// Resolves a key to its rule.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The rule, or <see langword="null"/>.</returns>
        public TRule Get(string key)
        {
            var normalized = Normalize(key);

            return normalized is null ? null : _catalog.Find(normalized);
        }

        /// <summary>
        /// Stops following the plugins.
        /// </summary>
        public void Dispose()
        {
            _catalog.Dispose();
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Returns the key a rule is filed under.
        /// </summary>
        /// <param name="key">The key as written. May be null.</param>
        /// <returns>The key, trimmed and in lower case, or <see langword="null"/> for a blank one.</returns>
        private static string Normalize(string key)
        {
            return string.IsNullOrWhiteSpace(key) ? null : key.Trim().ToLowerInvariant();
        }
    }
}
