using KleeneStar.Model.Entities;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The pages that belong to a page named by its key, the most relevant first. The board's
    /// counterpart of the editor add-on <c>ks-related</c>.
    /// </summary>
    /// <remarks>
    /// Settings: <c>key</c>, the key of the page, and <c>limit</c>, the number of entries
    /// (1 to 50, 5 by default).
    /// </remarks>
    public sealed class RelatedPagesWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_related";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 74;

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

            var pages = WebRestApi.EditorRelatedPages.Find(@object, WebRestApi.EditorObjectQuery.MaxItems);
            var limit = context.Number("limit", WebRestApi.EditorRelatedPages.DefaultMax, 1, 50);

            return ObjectWidgetLists.Slice(context, pages, limit, "kleenestar.core:dashboard.widget.related.empty");
        }
    }
}
