namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The objects of the board a WQL expression selects, as a list: the summary leading to the
    /// object, its key and its state - for example the open bugs, the assets due for an
    /// inspection, the issues changed this week.
    /// </summary>
    /// <remarks>
    /// Settings: <c>wql</c>, the expression (blank for every object of the board; without an
    /// <c>order by</c> the objects changed last come first, or the best matches when it searches a
    /// text), and <c>limit</c>, the number of
    /// entries of a page (1 to 50, 10 by default); more objects are paged. <c>hierarchy</c> arranges
    /// the objects below their parents (off by default).
    /// </remarks>
    public sealed class ObjectListWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_objects";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 10;

        /// <summary>
        /// Gets whether the widget applies the dashboard's search and quickfilters.
        /// </summary>
        public bool FiltersObjects => true;

        /// <summary>
        /// Computes the list.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns>The list, or the reason the expression is not valid.</returns>
        public DashboardWidgetData Load(DashboardWidgetContext context)
        {
            var query = context.Objects(context.Text("wql"), out var error, x => x.Updated);

            if (query is null)
            {
                return DashboardWidgetData.Failure(error);
            }

            return context.Flag("hierarchy")
                ? ObjectWidgetTree.Page(context, query, "kleenestar.core:dashboard.widget.objects.empty")
                : ObjectWidgetLists.Page(context, query, "kleenestar.core:dashboard.widget.objects.empty");
        }
    }
}
