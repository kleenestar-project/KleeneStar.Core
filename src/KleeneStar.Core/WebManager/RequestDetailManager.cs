using KleeneStar.Core.WebPortal;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using WebExpress.WebCore;
using WebExpress.WebCore.WebComponent;
using WebExpress.WebCore.WebPlugin;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The sources of the active plugins, collected by WebExpress's
    /// <see cref="PluginTypeCatalog{TItem}"/>. A plugin that leaves takes its sources with it.
    /// </summary>
    public sealed class RequestDetailManager : IRequestDetailManager
    {
        private readonly PluginTypeCatalog<IRequestDetailSource> _catalog = new(x => x.Key);
        private readonly IHttpServerContext _httpServerContext;

        /// <summary>
        /// Initializes a new instance of the manager. Invoked by WebExpress via reflection.
        /// </summary>
        /// <param name="componentHub">The component hub, or <see langword="null"/> without a host.</param>
        /// <param name="httpServerContext">The HTTP server context, or <see langword="null"/>.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private RequestDetailManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            _httpServerContext = httpServerContext;

            if (componentHub?.PluginManager is not null)
            {
                _catalog.Attach(componentHub, httpServerContext);
            }
        }

        /// <summary>
        /// Creates a manager outside a host, for <see cref="CoreHub"/> before or without one.
        /// </summary>
        /// <returns>A manager without sources.</returns>
        internal static RequestDetailManager CreateDetached()
        {
            return new RequestDetailManager(null, null);
        }

        /// <summary>
        /// Returns the sections of every source. One that fails is logged and left out.
        /// </summary>
        /// <param name="request">The object behind the request.</param>
        /// <returns>The sections in the order of their sources.</returns>
        public IReadOnlyList<RequestDetailSection> Read(ObjectEntity request)
        {
            if (request is null)
            {
                return [];
            }

            var sections = new List<RequestDetailSection>();

            foreach (var source in _catalog.Items.OrderBy(x => x.Order).ThenBy(x => x.Key, StringComparer.Ordinal))
            {
                try
                {
                    sections.AddRange((source.Read(request) ?? []).Where(x => x?.Entries?.Count > 0));
                }
                catch (Exception ex)
                {
                    // the request stays readable without what a plugin adds to it
                    _httpServerContext?.Log?.Exception(ex);
                }
            }

            return sections;
        }

        /// <summary>
        /// Adds a source that is no discovered type.
        /// </summary>
        /// <param name="source">The source.</param>
        public void Register(IRequestDetailSource source)
        {
            ArgumentNullException.ThrowIfNull(source);

            _catalog.Register(source);
        }

        /// <summary>
        /// Removes a source.
        /// </summary>
        /// <param name="key">The key of the source.</param>
        /// <returns><see langword="true"/> when it was known.</returns>
        public bool Unregister(string key)
        {
            return _catalog.Unregister(key);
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
