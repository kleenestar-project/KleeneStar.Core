using KleeneStar.Core.WebControl;
using KleeneStar.Model.Entities;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// One object named by its key - the release, the incident of the week, the page everybody
    /// needs - with its state and opening lines. The board's counterpart of the editor add-on
    /// <c>ks-object</c>.
    /// </summary>
    /// <remarks>
    /// Settings: <c>key</c>, the key of the object, in any workspace the reader may open.
    /// </remarks>
    public sealed class ObjectReferenceWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_object";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 70;

        /// <summary>
        /// Computes the reference.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns>The object, or why it cannot be shown.</returns>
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

            var item = new ObjectWidgetStates([@object]).Item(@object, context);
            var text = ProseText.ToPlainText(@object.Description);

            item.Teaser = string.IsNullOrWhiteSpace(text) ? null : ObjectWidgetText.Shorten(text);

            return DashboardWidgetData.List([item], null);
        }
    }
}
