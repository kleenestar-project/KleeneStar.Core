namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The number of objects of the board a WQL expression selects, as one large figure - the
    /// open incidents, the assets on loan.
    /// </summary>
    /// <remarks>
    /// Settings: <c>wql</c>, the expression (blank for every object of the board), and
    /// <c>label</c>, the caption below the figure.
    /// </remarks>
    public sealed class ObjectCountWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_count";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 20;

        /// <summary>
        /// Gets whether the widget applies the dashboard's search and quickfilters.
        /// </summary>
        public bool FiltersObjects => true;

        /// <summary>
        /// Counts the objects.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns>The figure, or the reason the expression is not valid.</returns>
        public DashboardWidgetData Load(DashboardWidgetContext context)
        {
            var query = context.Objects(context.Text("wql"), out var error);

            if (query is null)
            {
                return DashboardWidgetData.Failure(error);
            }

            return DashboardWidgetData.Number
            (
                context.Format(CoreHub.ObjectManager.CountObjects(query)),
                context.Text("label") ?? context.Translate("kleenestar.core:dashboard.widget.count.label")
            );
        }
    }
}
