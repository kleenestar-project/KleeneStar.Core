using KleeneStar.Core.WebPermission;
using System;
using System.Collections.Generic;
using System.Linq;
using WebExpress.WebApp.WebRestApi;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// The plan of the objects a filter selects.
    /// </summary>
    /// <param name="Tasks">The bars, and the classes they are grouped by.</param>
    /// <param name="Links">The dependencies among them.</param>
    /// <param name="Calendar">The working days, or <see langword="null"/> for every day.</param>
    /// <param name="Undated">The number of selected objects without a date, which have no bar.</param>
    /// <param name="Truncated">Whether objects were left out for their number.</param>
    public sealed record EditorObjectPlanResult
    (
        IReadOnlyList<RestApiGanttTask> Tasks,
        IReadOnlyList<RestApiGanttLink> Links,
        RestApiGanttCalendar Calendar,
        int Undated,
        bool Truncated
    );

    /// <summary>
    /// Builds the plan the add-on <c>ks-gantt</c> shows, from the data of the Gantt view of a
    /// workspace (<see cref="RestApiObjectKindGantt"/>).
    /// </summary>
    /// <remarks>
    /// The Gantt view puts an object without a date on the day it was raised, so that it can be
    /// dragged to where it belongs. In a page nothing can be dragged and such a bar would only
    /// claim a date, so these objects are counted instead. A date is the value of a field; where
    /// the reader may not read the values of a class
    /// (<see cref="ContentVisibility.ClassesWithoutFieldValues"/>), its objects have none.
    /// </remarks>
    public static class EditorObjectPlan
    {
        /// <summary>
        /// The most bars a page shows.
        /// </summary>
        public const int MaxBars = 200;

        /// <summary>
        /// Builds the plan of a filter.
        /// </summary>
        /// <param name="filter">The filter; its maximum is not regarded.</param>
        /// <param name="identityId">The reader.</param>
        /// <returns>The plan.</returns>
        public static EditorObjectPlanResult Read(EditorObjectFilter filter, Guid identityId)
        {
            var selected = EditorObjectQuery.Select(filter, identityId, out var truncated);
            var refused = ContentVisibility.ClassesWithoutFieldValues();
            var contexts = selected
                .Select(x => x.ClassId)
                .Distinct()
                .Where(x => !refused.Contains(x))
                .Select(CoreHub.ClassManager.GetClass)
                .Where(x => x is not null)
                .ToDictionary(x => x.Id, x => ObjectBoardProjection.BuildClassContext(x));
            var read = ObjectBoardProjection.ReadValues(selected, contexts.Values);

            bool IsDated(Model.Entities.Object @object)
            {
                return contexts.TryGetValue(@object.ClassId, out var context)
                    && new[] { context?.StartDateField, context?.EndDateField }
                        .Where(x => x is not null)
                        .Any(x => ObjectBoardProjection.ParseDate(read(@object.Id, x)) is not null);
            }

            var dated = selected.Where(IsDated).OrderBy(x => x.Created).ThenBy(x => x.Key).ToList();
            var shown = dated.Take(MaxBars).ToList();

            return new EditorObjectPlanResult
            (
                [.. RestApiObjectKindGantt.Tasks(shown)],
                RestApiObjectKindGantt.Links(shown),
                shown.Count == 0 ? null : ObjectPlanCalendar.Resolve(shown.Select(x => x.ClassId)),
                selected.Count - dated.Count,
                truncated || dated.Count > MaxBars
            );
        }
    }
}
