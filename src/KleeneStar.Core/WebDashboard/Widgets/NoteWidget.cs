namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// A free-text note in an accent tone. The client draws it from its settings alone
    /// (<c>widgets/kleenestar.js</c>); it is in the catalog so the add menus offer it.
    /// </summary>
    public sealed class NoteWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget, kept from the first boards that stored it.
        /// </summary>
        public string Key => "widget_kleenestar_note";

        /// <summary>
        /// Gets the position of the widget in the add menu: last, after the widgets showing data.
        /// </summary>
        public int Order => 1000;

        /// <summary>
        /// Answers nothing: the note carries its content in its settings.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns><see langword="null"/>.</returns>
        public DashboardWidgetData Load(DashboardWidgetContext context)
        {
            return null;
        }
    }
}
