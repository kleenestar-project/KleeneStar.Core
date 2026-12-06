using KleeneStar.Core.WebRestApi;
using System;
using System.Collections.Generic;
using System.Linq;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebDashboard.Widgets
{
    /// <summary>
    /// The objects of the board a WQL expression selects, broken down into one bar per state,
    /// status category, class, assignee or workspace - where the work piles up, who carries it.
    /// </summary>
    /// <remarks>
    /// Settings: <c>wql</c>, the expression; <c>groupBy</c>, one of <c>status</c> (default),
    /// <c>category</c>, <c>class</c>, <c>assignee</c> and <c>workspace</c>; <c>limit</c>, the
    /// number of bars (1 to 20, 8 by default), the remaining groups being summed into one.
    /// At most <see cref="ScanLimit"/> objects are counted.
    /// </remarks>
    public sealed class ObjectBreakdownWidget : IDashboardWidget
    {
        /// <summary>
        /// The most objects one breakdown counts.
        /// </summary>
        public const int ScanLimit = 2000;

        /// <summary>
        /// Gets the type id of the widget.
        /// </summary>
        public string Key => "kleenestar_breakdown";

        /// <summary>
        /// Gets the position of the widget in the add menu.
        /// </summary>
        public int Order => 30;

        /// <summary>
        /// Gets whether the widget applies the dashboard's search and quickfilters.
        /// </summary>
        public bool FiltersObjects => true;

        /// <summary>
        /// Computes the breakdown.
        /// </summary>
        /// <param name="context">The board, the reader and the settings.</param>
        /// <returns>The bars, or the reason the expression is not valid.</returns>
        public DashboardWidgetData Load(DashboardWidgetContext context)
        {
            var query = context.Objects(context.Text("wql"), out var error);

            if (query is null)
            {
                return DashboardWidgetData.Failure(error);
            }

            var objects = CoreHub.ObjectManager.GetObjects(query.WithPaging(0, ScanLimit)).ToList();
            var groupOf = Grouping(context.Text("groupBy")?.ToLowerInvariant(), objects, context);
            var limit = context.Number("limit", 8, 1, 20);

            var groups = objects
                .Select(groupOf)
                .GroupBy(x => x.Label, StringComparer.CurrentCultureIgnoreCase)
                .Select(x => new DashboardWidgetSegment { Label = x.Key, Value = x.Count(), Tone = x.First().Tone })
                .OrderByDescending(x => x.Value)
                .ThenBy(x => x.Label, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            if (groups.Count > limit)
            {
                var rest = groups.Skip(limit - 1).Sum(x => x.Value);

                groups = [.. groups.Take(limit - 1), new DashboardWidgetSegment
                {
                    Label = context.Translate("kleenestar.core:dashboard.widget.breakdown.other"),
                    Value = rest,
                    Tone = "secondary"
                }];
            }

            return DashboardWidgetData.Bars(groups, objects.Count, context.Translate("kleenestar.core:dashboard.widget.objects.empty"));
        }

        /// <summary>
        /// Returns the function that names the group of an object.
        /// </summary>
        /// <param name="groupBy">The setting naming what to group by.</param>
        /// <param name="objects">The objects to group.</param>
        /// <param name="context">The board.</param>
        /// <returns>The function answering the name and the tone of an object's group.</returns>
        private static Func<ObjectEntity, (string Label, string Tone)> Grouping(string groupBy, IReadOnlyCollection<ObjectEntity> objects, DashboardWidgetContext context)
        {
            var none = context.Translate("kleenestar.core:dashboard.widget.breakdown.none");

            switch (groupBy)
            {
                case "class":
                {
                    var names = objects.Select(x => x.ClassId).Distinct()
                        .ToDictionary(x => x, x => CoreHub.ClassManager.GetClass(x)?.Name);

                    return x => (names.GetValueOrDefault(x.ClassId) ?? none, null);
                }
                case "assignee":
                {
                    var unassigned = context.Translate("kleenestar.core:dashboard.widget.breakdown.unassigned");
                    var names = objects.Where(x => x.AssigneeId is not null).Select(x => x.AssigneeId.Value).Distinct()
                        .ToDictionary(x => x, x => CoreHub.IdentityManager.GetIdentity(x) is { } identity
                            ? identity.Name ?? identity.UserName
                            : null);

                    return x => x.AssigneeId is Guid id ? (names.GetValueOrDefault(id) ?? none, null) : (unassigned, "secondary");
                }
                case "workspace":
                {
                    var names = context.Workspaces.ToDictionary(x => x.Id, x => x.Name);

                    return x => (names.GetValueOrDefault(x.WorkspaceId) ?? none, null);
                }
                case "category":
                {
                    var states = new ObjectWidgetStates(objects);

                    return x => states.Of(x).Category is { } category
                        ? (ObjectBoardProjection.CategoryLabel(category), ObjectWidgetStates.Tone(category))
                        : (none, "secondary");
                }
                default:
                {
                    var states = new ObjectWidgetStates(objects);

                    return x =>
                    {
                        var (status, category) = states.Of(x);

                        return status is not null
                            ? (status.Name, ObjectWidgetStates.Tone(category))
                            : category is not null
                                ? (ObjectBoardProjection.CategoryLabel(category), ObjectWidgetStates.Tone(category))
                                : (none, "secondary");
                    };
                }
            }
        }
    }
}
