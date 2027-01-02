using KleeneStar.Core.WebApproval;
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
    /// The ways to determine an approver when an approval is requested, collected from the
    /// plugins by WebExpress's <see cref="PluginTypeCatalog{TItem}"/>: every <b>public sealed</b>
    /// <see cref="IApproverSource"/> with a public parameterless constructor.
    /// </summary>
    /// <remarks>
    /// A source with a blank key is skipped. A policy naming a source no plugin offers any more
    /// keeps it; its step goes to the reviewers named by <c>else</c>. Without a host
    /// <see cref="CoreHub.ApproverSourceManager"/> answers from a detached manager that knows the
    /// core's sources.
    /// </remarks>
    public sealed class ApproverSourceManager : IApproverSourceManager
    {
        private readonly PluginTypeCatalog<IApproverSource> _catalog = new(x => Normalize(x.Key));

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub, or <see langword="null"/> without a host.</param>
        /// <param name="httpServerContext">The HTTP server context, or <see langword="null"/>.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private ApproverSourceManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            if (componentHub?.PluginManager is not null)
            {
                _catalog.Attach(componentHub, httpServerContext);
            }
            else
            {
                _catalog.Collect(typeof(ApproverSourceManager).Assembly);
            }
        }

        /// <summary>
        /// Creates a manager outside a host, for <see cref="CoreHub"/> before or without one.
        /// </summary>
        /// <returns>A manager knowing the core's sources.</returns>
        internal static ApproverSourceManager CreateDetached()
        {
            return new ApproverSourceManager(null, null);
        }

        /// <summary>
        /// Gets the sources ordered by <see cref="IApproverSource.Order"/>, then key.
        /// </summary>
        public IEnumerable<IApproverSource> Sources => [.. _catalog.Items
            .OrderBy(x => x.Order)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)];

        /// <summary>
        /// Registers a source that is no type of a plugin (a test's stand-in). A source class of
        /// a plugin is found without this call.
        /// </summary>
        /// <param name="source">The source.</param>
        public void Register(IApproverSource source)
        {
            ArgumentNullException.ThrowIfNull(source);

            if (Normalize(source.Key) is null)
            {
                throw new ArgumentException("An approver source must carry a key.", nameof(source));
            }

            _catalog.Register(source);
        }

        /// <summary>
        /// Removes a registered source.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns><see langword="true"/> when a source was removed.</returns>
        public bool Unregister(string key)
        {
            var normalized = Normalize(key);

            return normalized is not null && _catalog.Unregister(normalized);
        }

        /// <summary>
        /// Returns the source of a key, ignoring case and surrounding blanks.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The source, or <see langword="null"/>.</returns>
        public IApproverSource Get(string key)
        {
            var normalized = Normalize(key);

            return normalized is null ? null : _catalog.Find(normalized);
        }

        /// <summary>
        /// Returns the key a source is filed under.
        /// </summary>
        /// <param name="key">The key. May be null.</param>
        /// <returns>The key, trimmed and in lower case, or <see langword="null"/> for a blank one.</returns>
        private static string Normalize(string key)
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
