using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebIndex.Queries;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The lists the widgets about the reader's own work share.
    /// </summary>
    internal static class ObjectWidgetLists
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
        /// Lists the first objects of a query that are not done yet.
        /// </summary>
        /// <param name="context">The board and the settings.</param>
        /// <param name="query">The objects, in the order they are listed.</param>
        /// <param name="emptyKey">The key of the text shown when nothing is open.</param>
        /// <returns>The list.</returns>
        public static DashboardWidgetData Open(DashboardWidgetContext context, IQuery<ObjectEntity> query, string emptyKey)
        {
            var limit = context.Number("limit", 10, 1, 50);
            var open = new List<ObjectEntity>();

            // the state is no column of the object, so the done ones are left out page by page
            for (var offset = 0; offset < ScanLimit; offset += PageSize)
            {
                var page = CoreHub.ObjectManager.GetObjects(query.WithPaging(offset, PageSize)).ToList();
                var pageStates = new ObjectWidgetStates(page);

                open.AddRange(page.Where(x => !pageStates.IsDone(x)));

                if (page.Count < PageSize)
                {
                    break;
                }
            }

            return Slice(context, open, limit, emptyKey);
        }

        /// <summary>
        /// Shows one page of a list that is already read.
        /// </summary>
        /// <param name="context">The board and the settings.</param>
        /// <param name="objects">All objects of the list.</param>
        /// <param name="limit">The entries of a page.</param>
        /// <param name="emptyKey">The key of the text shown without objects.</param>
        /// <returns>The page.</returns>
        public static DashboardWidgetData Slice(DashboardWidgetContext context, IReadOnlyList<ObjectEntity> objects, int limit, string emptyKey)
        {
            var offset = context.PageOffset(limit, objects.Count);
            var data = Of(context, [.. objects.Skip(offset).Take(limit)], emptyKey);

            data.Paging = DashboardWidgetPaging.Of(offset, limit, objects.Count);

            return data;
        }

        /// <summary>
        /// Lists the objects of a query page by page.
        /// </summary>
        /// <param name="context">The board and the settings.</param>
        /// <param name="query">The objects, in the order they are listed.</param>
        /// <param name="emptyKey">The key of the text shown without objects.</param>
        /// <returns>The list.</returns>
        public static DashboardWidgetData Page(DashboardWidgetContext context, IQuery<ObjectEntity> query, string emptyKey)
        {
            var limit = context.Number("limit", 10, 1, 50);
            var total = CoreHub.ObjectManager.CountObjects(query);
            var offset = context.PageOffset(limit, total);
            var data = Of(context, [.. CoreHub.ObjectManager.GetObjects(query.WithPaging(offset, limit))], emptyKey);

            data.Paging = DashboardWidgetPaging.Of(offset, limit, total);

            return data;
        }

        /// <summary>
        /// Lists objects with their state.
        /// </summary>
        /// <param name="context">The board.</param>
        /// <param name="objects">The objects.</param>
        /// <param name="emptyKey">The key of the text shown without objects.</param>
        /// <returns>The list.</returns>
        public static DashboardWidgetData Of(DashboardWidgetContext context, IReadOnlyList<ObjectEntity> objects, string emptyKey)
        {
            var states = new ObjectWidgetStates(objects);
            var data = DashboardWidgetData.List
            (
                [.. objects.Select(x => states.Item(x, context))],
                context.Translate(emptyKey)
            );

            ObjectWidgetColumns.Apply(data, objects, context);

            return data;
        }
    }
}
