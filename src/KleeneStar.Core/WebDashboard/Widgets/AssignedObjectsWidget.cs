using System;
using System.Collections.Generic;
using System.Linq;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The objects of the board assigned to the reader that are not done yet - the same board
    /// shows every reader their own work.
    /// </summary>
    /// <remarks>
    /// Settings: <c>wql</c>, an expression narrowing the objects further, and <c>limit</c>,
    /// the number of entries (1 to 50, 10 by default). The objects changed last come first.
    /// </remarks>
    public sealed class AssignedObjectsWidget : IDashboardWidget
    {
        /// <summary>
        /// The objects read in one go while looking for those not done.
        /// </summary>
        private const int PageSize = 50;

        /// <summary>
        /// The most objects looked at for one list.
        /// </summary>
        private const int ScanLimit = 500;

        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_assigned";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 50;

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
                return DashboardWidgetData.List([], context.Translate("kleenestar.core:dashboard.widget.assigned.anonymous"));
            }

            var query = context.Objects(context.Text("wql"), out var error, x => x.Updated);

            if (query is null)
            {
                return DashboardWidgetData.Failure(error);
            }

            var identityId = context.IdentityId;
            var limit = context.Number("limit", 10, 1, 50);
            var open = new List<ObjectEntity>();

            query = query.Where(x => x.AssigneeId == identityId);

            // the state is no column of the object, so the done ones are left out page by page
            for (var offset = 0; offset < ScanLimit && open.Count < limit; offset += PageSize)
            {
                var page = CoreHub.ObjectManager.GetObjects(query.WithPaging(offset, PageSize)).ToList();
                var pageStates = new ObjectWidgetStates(page);

                open.AddRange(page.Where(x => !pageStates.IsDone(x)).Take(limit - open.Count));

                if (page.Count < PageSize)
                {
                    break;
                }
            }

            var states = new ObjectWidgetStates(open);

            return DashboardWidgetData.List
            (
                [.. open.Select(x => states.Item(x, context))],
                context.Translate("kleenestar.core:dashboard.widget.assigned.empty")
            );
        }
    }
}
