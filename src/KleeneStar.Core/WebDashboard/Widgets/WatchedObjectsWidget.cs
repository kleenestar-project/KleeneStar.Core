using KleeneStar.Model.Entities;
using System;
using System.Linq;
using WebExpress.WebIndex.Queries;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The objects of the board the reader watches.
    /// </summary>
    /// <remarks>
    /// Settings: <c>wql</c>, an expression narrowing the objects further, and <c>limit</c>,
    /// the number of entries of a page (1 to 50, 10 by default); more objects are paged. The
    /// objects changed last come first.
    /// </remarks>
    public sealed class WatchedObjectsWidget : IDashboardWidget
    {
        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_watched";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 54;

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
            if (context.IdentityId == Guid.Empty)
            {
                return DashboardWidgetData.List([], context.Translate("kleenestar.core:dashboard.widget.watched.anonymous"));
            }

            var query = context.Objects(context.Text("wql"), out var error, x => x.Updated);

            if (query is null)
            {
                return DashboardWidgetData.Failure(error);
            }

            var identityId = context.IdentityId;
            var ids = CoreHub.WatcherManager
                .GetWatchers(new Query<ObjectWatcher>().Where(x => x.IdentityId == identityId))
                .Select(x => x.ObjectId)
                .ToList();

            return ObjectWidgetLists.Page(context, query.Where(x => ids.Contains(x.Id)), "kleenestar.core:dashboard.widget.watched.empty");
        }
    }
}
