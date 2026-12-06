using KleeneStar.Core.WebDashboard;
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
    /// The catalog of the widget types the dashboards offer (<see cref="IDashboardWidget"/>).
    /// </summary>
    /// <remarks>
    /// Items are found as every public sealed class implementing the contract with a public
    /// parameterless constructor, in the core and in every plugin; they come and go with their
    /// plugin. <see cref="Register"/> is for widgets that are no declared type.
    /// </remarks>
    public sealed class DashboardWidgetManager : IDashboardWidgetManager
    {
        private readonly PluginTypeCatalog<IDashboardWidget> _catalog = new(x => Normalize(x.Key));

        /// <summary>
        /// Initializes a new instance of the class.
        /// </summary>
        /// <param name="componentHub">The component hub, or <see langword="null"/> without a host.</param>
        /// <param name="httpServerContext">The reference to the context of the host.</param>
        [SuppressMessage("CodeQuality", "IDE0051:Remove unused private members", Justification = "Used via reflection.")]
        private DashboardWidgetManager(IComponentHub componentHub, IHttpServerContext httpServerContext)
        {
            if (componentHub?.PluginManager is not null)
            {
                _catalog.Attach(componentHub, httpServerContext);
            }
            else
            {
                // without a plugin manager (a test, a call before the host is up) the manager
                // knows its own assembly's widgets
                _catalog.Collect(typeof(DashboardWidgetManager).Assembly);
            }
        }

        /// <summary>
        /// Creates an instance that knows the core's widgets without a host.
        /// </summary>
        /// <returns>The manager.</returns>
        internal static DashboardWidgetManager CreateDetached()
        {
            return new DashboardWidgetManager(null, null);
        }

        /// <summary>
        /// Gets the version of the catalog, which changes whenever a plugin adds or removes widgets.
        /// </summary>
        public long Version => _catalog.Version;

        /// <summary>
        /// Gets every widget type, in the order of the add menu.
        /// </summary>
        public IEnumerable<IDashboardWidget> Widgets => [.. _catalog.Items
            .OrderBy(x => x.Order)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)];

        /// <summary>
        /// Adds a widget that is no declared type, for example a stand-in of a test.
        /// </summary>
        /// <param name="widget">The widget.</param>
        public void Register(IDashboardWidget widget)
        {
            ArgumentNullException.ThrowIfNull(widget);

            if (Normalize(widget.Key) is null)
            {
                throw new ArgumentException("A dashboard widget must carry a key.", nameof(widget));
            }

            _catalog.Register(widget);
        }

        /// <summary>
        /// Removes a registered widget.
        /// </summary>
        /// <param name="key">The type id of the widget.</param>
        /// <returns>Whether a widget was removed.</returns>
        public bool Unregister(string key)
        {
            var normalized = Normalize(key);

            return normalized is not null && _catalog.Unregister(normalized);
        }

        /// <summary>
        /// Returns the widget of a type id.
        /// </summary>
        /// <param name="key">The type id, compared without case.</param>
        /// <returns>The widget, or <see langword="null"/> when no widget carries the id.</returns>
        public IDashboardWidget Get(string key)
        {
            var normalized = Normalize(key);

            return normalized is null ? null : _catalog.Find(normalized);
        }

        /// <summary>
        /// Brings a type id into the form the catalog compares.
        /// </summary>
        /// <param name="key">The type id.</param>
        /// <returns>The normalized id, or <see langword="null"/> when it is blank.</returns>
        public static string Normalize(string key)
        {
            return string.IsNullOrWhiteSpace(key) ? null : key.Trim().ToLowerInvariant();
        }

        /// <summary>
        /// Releases the catalog.
        /// </summary>
        public void Dispose()
        {
            _catalog.Dispose();
        }
    }
}
