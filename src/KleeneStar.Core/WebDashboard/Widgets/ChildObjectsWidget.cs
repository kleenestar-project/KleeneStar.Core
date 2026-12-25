using KleeneStar.Model.Entities;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The objects directly below an object named by its key - the pages of a section, the
    /// parts of an epic. The board's counterpart of the editor add-on <c>ks-children</c>.
    /// </summary>
    /// <remarks>
    /// Settings: <c>key</c>, the key of the parent, and <c>limit</c>, the number of entries
    /// (1 to 50, 10 by default), by title.
    /// </remarks>
    public sealed class ChildObjectsWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_children";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 72;

        /// <summary>
        /// Computes the list.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns>The list, or why it cannot be shown.</returns>
        public DashboardWidgetData Load(DashboardWidgetContext context)
        {
            var name = context.Text("key");

            if (name is null)
            {
                return DashboardWidgetData.List([], context.Translate("kleenestar.core:dashboard.widget.key.missing"));
            }

            // read through the object manager: a record the reader may not open is not found
            var @object = CoreHub.ObjectManager.GetObjectByKey(name);

            if (@object is null || @object.State != WorkspaceState.Active)
            {
                return DashboardWidgetData.Failure(context.Translate("kleenestar.core:dashboard.widget.key.notfound"));
            }

            var id = @object.Id;
            var children = new Query<Model.Entities.Object>()
                .Where(x => x.ParentId == id)
                .Where(x => x.State == WorkspaceState.Active)
                .OrderByAsc(x => x.Summary);

            return ObjectWidgetLists.Page(context, children, "kleenestar.core:dashboard.widget.children.empty");
        }
    }
}
