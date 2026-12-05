namespace KleeneStar.Core.WebDashboard
{
    /// <summary>
    /// Describes a type of widget the dashboards of KleeneStar offer - the dashboard tabs of the
    /// issue and asset overviews and the dashboard tabs of an insight. The core ships its
    /// widgets; a plugin contributes another by declaring a public sealed class implementing
    /// this contract with a public parameterless constructor, which
    /// <see cref="CoreHub.DashboardWidgetManager"/> finds by itself.
    /// </summary>
    /// <remarks>
    /// A widget has two halves. The client half is registered with the framework's widget
    /// registry under <see cref="Key"/> and brings the title, the icon and the settings the
    /// widget's dialog shows; it draws what the server half answers. The server half is this
    /// contract: the board's endpoint asks it for the widget's content in the board's
    /// context (<see cref="DashboardWidgetContext"/>), which carries the workspaces and the kind
    /// the board stands for, the insight it belongs to and the reader, so a widget shows only
    /// what the reader may see where the board is. A widget drawn by the client alone - a note
    /// - answers <see langword="null"/>.
    /// </remarks>
    public interface IDashboardWidget
    {
        /// <summary>
        /// Gets the type id the widget is stored under and registered with on the client, for
        /// example <c>kleenestar_objects</c>. Ids are compared without case.
        /// </summary>
        string Key { get; }

        /// <summary>
        /// Gets the position of the widget in the add menu of a board; lower first.
        /// </summary>
        int Order { get; }

        /// <summary>
        /// Gets whether the widget applies the dashboard's search and quickfilters to its object query.
        /// </summary>
        bool FiltersObjects => false;

        /// <summary>
        /// Computes the content of one widget on a board.
        /// </summary>
        /// <param name="context">The board, the reader and the widget's settings.</param>
        /// <returns>
        /// The content to draw, or <see langword="null"/> for a widget the client draws alone.
        /// </returns>
        DashboardWidgetData Load(DashboardWidgetContext context);
    }
}
