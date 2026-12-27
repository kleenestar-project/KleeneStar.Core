using KleeneStar.Core.WebDataImport;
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
    /// The import sources of all plugins, collected by WebExpress's
    /// <see cref="PluginTypeCatalog{TItem}"/>: every <b>public sealed</b> <see cref="IImportSource"/>
    /// with a public parameterless constructor. The core ships CSV, JSON and database.
    /// </summary>
    public sealed class ImportSourceManager : IImportSourceManager
    {
        private readonly PluginTypeCatalog<IImportSource> _catalog = new(x => Normalize(x.Key));

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub, or null without a host.</param>
        /// <param name="httpServerContext">The HTTP server context, or null.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private ImportSourceManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            if (componentHub?.PluginManager is not null)
            {
                _catalog.Attach(componentHub, httpServerContext);
            }
            else
            {
                _catalog.Collect(typeof(ImportSourceManager).Assembly);
            }
        }

        /// <summary>Gets the sources in their order.</summary>
        public IEnumerable<IImportSource> Sources => [.. _catalog.Items.OrderBy(x => x.Order).ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)];

        /// <summary>
        /// Adds a source that is no type of a plugin.
        /// </summary>
        /// <param name="source">The source.</param>
        public void Register(IImportSource source)
        {
            ArgumentNullException.ThrowIfNull(source);

            _catalog.Register(source);
        }

        /// <summary>
        /// Returns a source.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns>The source, or null.</returns>
        public IImportSource Get(string key)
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
        }

        private static string Normalize(string key)
        {
            return string.IsNullOrWhiteSpace(key) ? null : key.Trim().ToLowerInvariant();
        }
    }
}
