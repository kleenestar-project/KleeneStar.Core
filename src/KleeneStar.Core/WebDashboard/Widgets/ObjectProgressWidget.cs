using KleeneStar.Core.WebRestApi;
using System.Linq;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// How far the objects of the board a WQL expression selects have come: one bar split by
    /// status category - to do, in progress, waiting, done - and the share done.
    /// </summary>
    /// <remarks>
    /// Settings: <c>wql</c>, the expression, for example the issues of a release. Objects
    /// without a workflow are left out, since they have no way to be done. At most
    /// <see cref="ObjectBreakdownWidget.ScanLimit"/> objects are counted.
    /// </remarks>
    public sealed class ObjectProgressWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_progress";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 40;

        /// <summary>
        /// Gets whether the widget applies the dashboard's search and quickfilters.
        /// </summary>
        public bool FiltersObjects => true;

        /// <summary>
        /// Computes the progress.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns>The segments, or the reason the expression is not valid.</returns>
        public DashboardWidgetData Load(DashboardWidgetContext context)
        {
            var query = context.Objects(context.Text("wql"), out var error);

            if (query is null)
            {
                return DashboardWidgetData.Failure(error);
            }

            var objects = CoreHub.ObjectManager.GetObjects(query.WithPaging(0, ObjectBreakdownWidget.ScanLimit)).ToList();
            var states = new ObjectWidgetStates(objects);
            var categories = objects
                .Select(x => states.Of(x).Category)
                .Where(x => x is not null)
                .ToList();

            var segments = ObjectBoardProjection.GetOrderedCategories()
                .Select(category => new DashboardWidgetSegment
                {
                    Label = ObjectBoardProjection.CategoryLabel(category),
                    Value = categories.Count(x => x.Id == category.Id),
                    Tone = ObjectWidgetStates.Tone(category)
                })
                .Where(x => x.Value > 0)
                .ToList();

            var done = categories.Count(x => ObjectBoardProjection.Normalize(x.Name) == "done");
            var percent = categories.Count == 0 ? 0 : (int)System.Math.Round(100.0 * done / categories.Count);

            return DashboardWidgetData.Progress
            (
                segments,
                categories.Count,
                context.Translate("kleenestar.core:dashboard.widget.progress.label", percent, context.Format(done), context.Format(categories.Count)),
                context.Translate("kleenestar.core:dashboard.widget.progress.empty")
            );
        }
    }
}
