using KleeneStar.Core.WebInsight.Reports;
using KleeneStar.Core.WebManager;
using KleeneStar.Model.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using WebExpress.WebApp.WebRestApi;
using WebExpress.WebCore.WebMessage;
using ObjectEntity = KleeneStar.Model.Entities.Object;

namespace KleeneStar.Core.WebRestApi
{
    /// <summary>
    /// Measures the actual line of a sprint's burndown from the moments its items were
    /// completed, read from the history of their workflow field.
    /// </summary>
    /// <remarks>
    /// The framework's sprint overview knows only the points open now and draws the actual
    /// line as a straight descent from the start to today. The moment an item reached its
    /// done category is recorded, though (<see cref="InsightReportSource"/> replays it for
    /// the reports), so the line can be measured instead: one point per completed item at
    /// the moment it was completed, the remaining points dropping by its story points. An
    /// item done with no recorded change (seeded, or older than the history) is taken as
    /// completed when it was last changed. A sprint without any estimate is measured by its
    /// items (the overview's <c>unit</c>, <see cref="RestApiScrumEstimate"/>): every completed
    /// item then drops the line by one.
    /// </remarks>
    public static class SprintBurndown
    {
        /// <summary>
        /// One item of the sprint that is done, with the moment it was completed.
        /// </summary>
        /// <param name="Key">The key of the item.</param>
        /// <param name="Title">The summary of the item.</param>
        /// <param name="Points">What it burns down: its story points, or one when the sprint is
        /// measured by its items.</param>
        /// <param name="Completed">The moment it reached its done category, in UTC.</param>
        public sealed record Completion(string Key, string Title, int Points, DateTime Completed);

        /// <summary>
        /// One measured point of the actual line.
        /// </summary>
        /// <param name="Day">The sprint day, a fraction counted from the start.</param>
        /// <param name="Remaining">The points still open after it.</param>
        /// <param name="Key">The key of the item completed, or <see langword="null"/> for the start and today.</param>
        /// <param name="Title">The summary of the item completed.</param>
        /// <param name="At">The moment, in UTC.</param>
        /// <param name="Now">Whether the point is the present.</param>
        public sealed record Point(double Day, double Remaining, string Key, string Title, DateTime? At, bool Now);

        /// <summary>
        /// Measures the actual line.
        /// </summary>
        /// <param name="start">The first day of the sprint, as a date in UTC.</param>
        /// <param name="daysTotal">The length of the sprint in days.</param>
        /// <param name="daysElapsed">The days of the sprint that have passed.</param>
        /// <param name="committed">The points committed to the sprint.</param>
        /// <param name="completions">The items of the sprint that are done.</param>
        /// <param name="now">The present, in UTC.</param>
        /// <returns>
        /// The remaining points at the start of every sprint day up to today (today's value
        /// last), and the measured points: the start, one per completed item in time order, and
        /// today.
        /// </returns>
        public static (double[] Actual, IReadOnlyList<Point> Points) Measure
        (
            DateTime start,
            int daysTotal,
            int daysElapsed,
            int committed,
            IEnumerable<Completion> completions,
            DateTime now
        )
        {
            var ordered = (completions ?? []).OrderBy(x => x.Completed).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
            var lastDay = Math.Max(daysTotal, 0);
            double Day(DateTime at) => Math.Clamp((at - start).TotalDays, 0, lastDay);
            double RemainingAt(DateTime at) => committed - ordered.Where(x => x.Completed <= at).Sum(x => x.Points);

            var points = new List<Point> { new(0, committed, null, null, start, false) };
            var remaining = (double)committed;

            foreach (var item in ordered)
            {
                remaining -= item.Points;
                points.Add(new Point(Math.Round(Day(item.Completed), 3), remaining, item.Key, item.Title, item.Completed, false));
            }

            points.Add(new Point(Math.Round(Day(now), 3), remaining, null, null, now, true));

            var elapsed = Math.Max(daysElapsed, 0);
            var actual = new double[elapsed + 1];

            for (var i = 0; i < elapsed; i++)
            {
                var moment = start.AddDays(i);

                actual[i] = RemainingAt(moment < now ? moment : now);
            }

            // today's value counts everything done so far, even what is dated ahead of the clock
            actual[elapsed] = remaining;

            return (actual, points);
        }

        /// <summary>
        /// Returns the items of a sprint that are done, each with the moment it was completed.
        /// </summary>
        /// <param name="items">The items of the sprint, as read through the object manager.</param>
        /// <param name="isDone">Whether an item counts as done, the way the overview counts it.</param>
        /// <param name="weight">What an item burns down, in the unit of the sprint.</param>
        /// <param name="now">The present, in UTC.</param>
        /// <returns>The completions.</returns>
        public static IReadOnlyList<Completion> Completions(IReadOnlyList<ObjectEntity> items, Func<ObjectEntity, bool> isDone, Func<ObjectEntity, int> weight, DateTime now)
        {
            var done = (items ?? []).Where(isDone).ToList();

            if (done.Count == 0)
            {
                return [];
            }

            var history = InsightReportSource.Build(done, now).ToDictionary(x => x.Id);

            return
            [
                .. done.Select(item =>
                {
                    var resolved = history.TryGetValue(item.Id, out var report)
                        ? report.Resolutions().Cast<DateTime?>().LastOrDefault()
                        : null;
                    var completed = resolved ?? item.Updated;

                    return new Completion(item.Key, item.Summary, weight(item), completed > now ? now : completed);
                })
            ];
        }

        /// <summary>
        /// Replaces the actual line of the sprint overview the framework answered by the
        /// measured one and adds the measured points.
        /// </summary>
        /// <param name="response">The answer of the framework's sprint endpoint.</param>
        /// <param name="sprint">The active sprint.</param>
        /// <param name="items">The items of the sprint.</param>
        /// <param name="isDone">Whether an item counts as done, the way the overview counts it.</param>
        /// <param name="now">The present, in UTC.</param>
        /// <returns>The answer, changed when it carries an overview of the sprint.</returns>
        public static IResponse Apply(IResponse response, Sprint sprint, IReadOnlyList<ObjectEntity> items, Func<ObjectEntity, bool> isDone, DateTime now)
        {
            if (sprint?.Start is null || response is not Response answer || answer.Content is not byte[] bytes || bytes.Length == 0)
            {
                return response;
            }

            JsonNode node;

            try
            {
                node = JsonNode.Parse(bytes);
            }
            catch (JsonException)
            {
                return response;
            }

            if (node is not JsonObject overview || overview["burndown"] is not JsonObject burndown)
            {
                return response;
            }

            // the framework decided the unit from the items it was given; the line burns in it
            var byPoints = string.Equals(overview["unit"]?.GetValue<string>() ?? RestApiScrumEstimate.Points, RestApiScrumEstimate.Points, StringComparison.OrdinalIgnoreCase);
            var estimates = byPoints ? ObjectEstimate.Of(items) : null;
            int Weight(ObjectEntity item) => byPoints ? Math.Max(0, estimates.GetValueOrDefault(item.Id) ?? 0) : 1;

            var start = DateTime.SpecifyKind(sprint.Start.Value.Date, DateTimeKind.Utc);
            var (actual, points) = Measure
            (
                start,
                overview["daysTotal"]?.GetValue<int>() ?? 0,
                overview["daysElapsed"]?.GetValue<int>() ?? 0,
                overview["committedPoints"]?.GetValue<int>() ?? 0,
                Completions(items, isDone, Weight, now),
                now
            );

            burndown["actual"] = new JsonArray([.. actual.Select(x => (JsonNode)JsonValue.Create(x))]);
            burndown["points"] = new JsonArray([.. points.Select(ToJson)]);

            answer.Content = JsonSerializer.SerializeToUtf8Bytes(overview);

            return answer;
        }

        /// <summary>
        /// Writes a measured point the way the client reads it.
        /// </summary>
        /// <param name="point">The point.</param>
        /// <returns>The JSON object.</returns>
        private static JsonNode ToJson(Point point)
        {
            var json = new JsonObject
            {
                ["day"] = point.Day,
                ["remaining"] = point.Remaining
            };

            if (point.Key is not null)
            {
                json["key"] = point.Key;
                json["title"] = point.Title;
            }

            if (point.At is DateTime at)
            {
                json["at"] = DateTime.SpecifyKind(at, DateTimeKind.Utc).ToString("O");
            }

            if (point.Now)
            {
                json["now"] = true;
            }

            return json;
        }
    }
}
