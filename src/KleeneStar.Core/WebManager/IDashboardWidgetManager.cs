using KleeneStar.Core.WebDashboard;
using System.Collections.Generic;
using WebExpress.WebCore.WebComponent;

namespace KleeneStar.Core.WebManager
{
    /// <summary>
    /// The catalog of the widget types the dashboards offer. The core ships its widgets and a
    /// plugin contributes more by declaring them (<see cref="IDashboardWidget"/>); the
    /// endpoints of the boards list the catalog in their add menus and ask it for the content
    /// of every widget they show.
    /// </summary>
    public interface IDashboardWidgetManager : IComponentManager
    {
        /// <summary>
        /// Gets the version of the catalog, which changes whenever a plugin adds or removes widgets.
        /// </summary>
        long Version { get; }

        /// <summary>
        /// Gets every widget type, in the order of the add menu.
        /// </summary>
        IEnumerable<IDashboardWidget> Widgets { get; }

        /// <summary>
        /// Adds a widget that is no declared type, for example a stand-in of a test.
        /// </summary>
        /// <param name="widget">The widget.</param>
        void Register(IDashboardWidget widget);

        /// <summary>
        /// Removes a registered widget.
        /// </summary>
        /// <param name="key">The type id of the widget.</param>
        /// <returns>Whether a widget was removed.</returns>
        bool Unregister(string key);

        /// <summary>
        /// Returns the widget of a type id.
        /// </summary>
        /// <param name="key">The type id, compared without case.</param>
        /// <returns>The widget, or <see langword="null"/> when no widget carries the id.</returns>
        IDashboardWidget Get(string key);
    }
}
